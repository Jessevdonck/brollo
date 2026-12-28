#!/bin/bash
# Installs the app from Brollo.dmg on this Mac, lets it scan and search, and updates it. Only for GitHub.
# Example: test.sh <folder with an older version> <folder with the new version>
set -euo pipefail

old=$(cd "$1" && pwd)
new=$(cd "$2" && pwd)
new_version=$(jq -r '.Assets[0].Version' "$new/releases.osx-arm64.json")
root=$(cd "$(dirname "$0")/../../.." && pwd)
app=/Applications/Brollo.app
data="$HOME/Library/Application Support/Brollo"
api=http://localhost:5210/api
photos=$HOME/Pictures/Test
shots=$root/artifacts/screenshots
mkdir -p "$photos" "$shots"

fail() {
    echo "FAILED: $1" >&2
    screencapture -x "$shots/failed.png" || true
    cat "$data/log.txt" >&2 || true
    exit 1
}

wait_for() {
    local description=$1 seconds=$2
    shift 2
    for ((i = 0; i < seconds; i++)); do
        if "$@" > /dev/null 2>&1; then
            echo "OK: $description (${i}s)"
            return
        fi
        sleep 1
    done
    fail "$description"
}

get() { curl --fail --silent --get "$api/$1" "${@:2}"; }
runs() { get library; }
is_stopped() { ! pgrep -f "$app/Contents/MacOS/Brollo.Api"; }
can_search() { get index; }
is_scanned() { get index | jq -e '.running == false and .lastResult != null'; }
version() { /usr/libexec/PlistBuddy -c 'Print CFBundleShortVersionString' "$app/Contents/Info.plist"; }

is_updated() { [ "$(version)" = "$new_version" ]; }

finds() {
    local query=$1 expected=$2 found
    found=$(get search --data-urlencode "query=$query" | jq -r '.[0].path // "nothing"')
    [ "$found" = "$expected" ] || fail "'$query' finds $found instead of $expected"
    echo "OK: '$query' finds $found"
}

install() {
    local disk
    disk=$(mktemp -d)
    hdiutil attach "$1/Brollo.dmg" -nobrowse -mountpoint "$disk" > /dev/null
    rm -rf "$app"
    ditto "$disk/Brollo.app" "$app"
    hdiutil detach "$disk" > /dev/null
    codesign --verify --deep --strict "$app" || fail "The signature is not right"
}

cp "$root"/tests/reference/images/*.jpg "$photos"
sips -s format heic "$photos/pizza.jpg" --out "$photos/pizza.heic" > /dev/null
rm "$photos/pizza.jpg"
"$root/artifacts/cache/ffmpeg-mac/ffmpeg" -y -v error -loop 1 -i "$photos/sunflower.jpg" \
    -i "$root/tests/reference/audio/speech.wav" -shortest -r 10 -vf scale=640:480 -c:v mpeg4 -q:v 3 "$photos/talk.mp4"
rm "$photos/sunflower.jpg"
mkdir -p "$photos/Photos Library.photoslibrary"
cp "$photos/cat.jpg" "$photos/Photos Library.photoslibrary"

install "$old"
echo "What macOS says about a downloaded copy:"
spctl --assess --verbose=4 "$app" || true

(cd "$new" && exec python3 -m http.server 9000 > /dev/null 2>&1) &
server=$!
trap 'kill $server' EXIT
wait_for "The server with the update starts" 30 curl --fail --silent http://localhost:9000/releases.osx-arm64.json

open --env Library__UpdateUrl=http://localhost:9000/ "$app"
wait_for "Brollo starts" 60 runs
sleep 5
screencapture -x "$shots/start.png"
[ "$(get library | jq .canPickFolder)" = true ] || fail "Choosing a folder in a window is not possible"

curl --fail --silent --json "{\"folder\": \"$photos\"}" --request PUT "$api/library"
sleep 3
wait_for "The folder is open" 30 runs
if ! can_search; then
    curl --fail --silent --json '{"parts": ["places", "dutch", "speech"]}' "$api/models"
    wait_for "The models are downloaded" 1200 can_search
fi

wait_for "The scan is ready" 600 is_scanned
get index
echo
screencapture -x "$shots/scanned.png"
finds "a cat" cat.jpg
finds "pizza" pizza.heic
finds "een hond" dog.jpg
finds "a sunflower" talk.mp4
get search --data-urlencode "query=ask not what your country can do for you" |
    jq -e '.[0].path == "talk.mp4" and .[0].moments[0].text != null' > /dev/null || fail "Spoken words are not found"
echo "OK: spoken words find talk.mp4"
[ "$(get search --data-urlencode 'query=photo' --data-urlencode limit=200 | jq '[.[] | select(.path | contains("photoslibrary"))] | length')" = 0 ] ||
    fail "The library of Photos is scanned"
answer=$(echo '{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"search_media","arguments":{"query":"a cat"}}}' |
    node "$root/tools/extension/server.js")
[[ $answer == *cat.jpg* ]] || fail "The extension for an AI assistant answers $answer"
echo "OK: the extension for an AI assistant finds cat.jpg"
wait_for "The update is downloaded" 60 grep -q "is installed when Brollo stops" "$data/log.txt"

open "$app"
sleep 2
[ "$(pgrep -f "$app/Contents/MacOS/Brollo.Api$" | wc -l)" -eq 1 ] || fail "Brollo runs twice"
osascript -e 'quit app "Brollo"'
wait_for "Brollo stops" 60 is_stopped
wait_for "The update is installed" 60 is_updated
codesign --verify --deep --strict "$app" || fail "The signature is not right after the update"

open --env Library__UpdateUrl= "$app"
wait_for "The new version starts" 60 runs
wait_for "The new version has the photos" 60 finds "a cat" cat.jpg
osascript -e 'quit app "Brollo"'
wait_for "The new version stops" 60 is_stopped

open --env Library__UpdateUrl= "$app"
wait_for "Brollo starts again" 60 runs
curl --silent --request POST "$api/folders/pick" > /dev/null &
sleep 5
screencapture -x "$shots/folder-window.png"
osascript -e 'quit app "Brollo"' &
wait_for "Brollo stops while the folder window is open" 30 is_stopped
