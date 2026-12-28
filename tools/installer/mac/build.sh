#!/bin/bash
# Makes the app for Macs with an Apple chip in artifacts/mac. Example: build.sh 0.1.0
set -euo pipefail

version=${1:-}
[[ $version =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo "Give a version, such as 0.1.0" >&2; exit 1; }
here=$(cd "$(dirname "$0")" && pwd)
root=$(cd "$here/../../.." && pwd)
output=${2:-$root/artifacts/mac}
cache=$root/artifacts/cache
work=$root/artifacts/mac-app
bundle=$work/Brollo.app
programs=$bundle/Contents/MacOS
resources=$bundle/Contents/Resources

rm -rf "$work"
mkdir -p "$work" "$programs" "$resources/licenses" "$output"
"$here/build-ffmpeg.sh" "$cache/ffmpeg-mac"

dotnet publish "$root/src/Brollo.Api" --configuration Release --runtime osx-arm64 --self-contained \
    --output "$work/publish" -p:PublishSingleFile=true -p:IsDesktopApp=true "-p:Version=$version" -p:DebugType=none

# macOS only allows signed programs in this folder, so everything else goes to the other one.
cd "$work/publish"
mv Brollo.Api ./*.dylib "$programs"
mkdir "$programs/runtimes"
mv runtimes/macos-arm64 "$programs/runtimes"
mv wwwroot models.json appsettings.json "$resources"
cp "$cache/ffmpeg-mac/ffmpeg" "$programs"
cp "$here/appsettings.Production.json" "$here/menu-bar.png" "$resources"
sed "s/VERSION/$version/" "$here/Info.plist" > "$bundle/Contents/Info.plist"

mkdir "$work/brollo.iconset"
for size in 16 32 128 256 512; do
    sips -z $size $size "$here/icon.png" --out "$work/brollo.iconset/icon_${size}x$size.png" > /dev/null
    sips -z $((size * 2)) $((size * 2)) "$here/icon.png" --out "$work/brollo.iconset/icon_${size}x$size@2x.png" > /dev/null
done
iconutil --convert icns "$work/brollo.iconset" --output "$resources/brollo.icns"

packages=$(dotnet nuget locals global-packages --list | sed 's/^global-packages: //')
package_folder() {
    local folder
    folder=$(jq -r --arg name "$1/" \
        '[.libraries | to_entries[] | select(.key | startswith($name)) | .value.path][0] // empty' \
        "$root/src/Brollo.Api/obj/project.assets.json")
    [ -n "$folder" ] || { echo "The package $1 is missing." >&2; return 1; }
    echo "$packages/$folder"
}

copy_license() {
    cp "$1" "$resources/licenses/$2"
}

cp "$root/LICENSE" "$root/THIRD-PARTY-NOTICES.md" "$resources"
cp "$root"/licenses/* "$resources/licenses"
copy_license "$resources/wwwroot/3rdpartylicenses.txt" web-page.txt
copy_license "$cache/ffmpeg-mac/FFmpeg.txt" FFmpeg.txt
copy_license "$cache/ffmpeg-mac/FFmpeg source.txt" "FFmpeg source.txt"
copy_license "$cache/ffmpeg-mac/dav1d.txt" dav1d.txt
magick=$(package_folder Magick.NET-Q8-AnyCPU)
copy_license "$magick/Notice.txt" Magick.NET.txt
whisper=$(package_folder Whisper.net)
copy_license "$whisper/LICENSE" Whisper.net.txt
onnx=$(package_folder Microsoft.ML.OnnxRuntime)
copy_license "$onnx/LICENSE" "ONNX Runtime.txt"
copy_license "$onnx/ThirdPartyNotices.txt" "ONNX Runtime notices.txt"
tokenizers=$(package_folder Microsoft.ML.Tokenizers)
copy_license "$tokenizers/LICENSE" Microsoft.ML.Tokenizers.txt
copy_license "$tokenizers/THIRD-PARTY-NOTICES.TXT" "Microsoft.ML.Tokenizers notices.txt"
dotnet_folder=$(dirname "$(realpath "$(which dotnet)")")
copy_license "$dotnet_folder/LICENSE.txt" .NET.txt
copy_license "$dotnet_folder/ThirdPartyNotices.txt" ".NET notices.txt"

# Without an account at Apple, "-" signs the app without a name. An Apple chip does not start anything unsigned.
cd "$root"
dotnet tool restore
dotnet vpk pack --packId BrolloApp --packTitle Brollo --packAuthors Brollo --packVersion "$version" \
    --packDir "$bundle" --mainExe Brollo.Api --runtime osx-arm64 --channel osx-arm64 \
    --signAppIdentity - --noInst --outputDir "$output"

# The window that opens from this file shows the app next to the folder it has to go to.
mkdir "$work/disk"
ditto -x -k "$output/BrolloApp-osx-arm64-Portable.zip" "$work/disk"
codesign --verify --deep --strict "$work/disk/Brollo.app"
ln -s /Applications "$work/disk/Applications"
rm -f "$output/Brollo.dmg"
hdiutil create -volname Brollo -srcfolder "$work/disk" -format UDZO "$output/Brollo.dmg"
cp "$output/Brollo.dmg" "$output/Brollo-$version.dmg"
