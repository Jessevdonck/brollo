#!/bin/bash
# Builds FFmpeg without the parts under the GPL, because nobody offers such a build for a Mac.
set -euo pipefail

output=$1
ffmpeg=ffmpeg-9.1
ffmpeg_url=https://ffmpeg.org/releases/$ffmpeg.tar.xz
ffmpeg_hash=1a4d394ae63d190a526cd052eb4415c156b5c5e2df37efab41a7de0b8fde2433
dav1d=dav1d-1.6.0
dav1d_url=https://downloads.videolan.org/pub/videolan/dav1d/1.6.0/$dav1d.tar.xz
dav1d_hash=bf6e056c1260cd0de03bacc41a49c738809750c7c3544ec2629070dc512562b7

if [ -f "$output/ffmpeg" ]; then
    exit
fi

export MACOSX_DEPLOYMENT_TARGET=15.0
work=$(mktemp -d)
cd "$work"

get() {
    curl --fail --silent --show-error --location --retry 3 --output "$2.tar.xz" "$1"
    echo "$3  $2.tar.xz" | shasum -a 256 --check
    tar -xf "$2.tar.xz"
}

get $ffmpeg_url $ffmpeg $ffmpeg_hash
get $dav1d_url $dav1d $dav1d_hash

meson setup "$dav1d/build" $dav1d --prefix="$work/libraries" --libdir=lib --buildtype=release \
    --default-library=static -Denable_tools=false -Denable_tests=false
ninja -C "$dav1d/build" install

# Without "autodetect", it can't use a library that is only on this computer.
cd $ffmpeg
PKG_CONFIG_PATH="$work/libraries/lib/pkgconfig" ./configure --disable-autodetect --disable-network --disable-doc \
    --disable-ffplay --disable-ffprobe --enable-zlib --enable-videotoolbox --enable-libdav1d --pkg-config-flags=--static
make -j"$(sysctl -n hw.ncpu)" ffmpeg

mkdir -p "$output"
cp ffmpeg "$output"
cp COPYING.LGPLv2.1 "$output/FFmpeg.txt"
cp ../$dav1d/COPYING "$output/dav1d.txt"
cat > "$output/FFmpeg source.txt" << END
ffmpeg is built from $ffmpeg_url, unchanged, with $dav1d_url
The build script is at https://github.com/Jessevdonck/brollo/blob/main/tools/installer/mac/build-ffmpeg.sh
END
rm -rf "$work"
