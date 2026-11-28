#!/usr/bin/env bash
# Download BotHiderApi.dll so CS2PlayBots can compile against the shared capability.
# The DLL is not shipped inside the plugin. The server copy lives in
# addons/counterstrikesharp/shared/BotHiderApi and is installed by make.
set -euo pipefail
cd "$(dirname "$0")/.."

tag="${BOT_HIDER_TAG:-v0.7.2}"
dest="libs/BotHiderApi.dll"
if [[ -f "$dest" && "${FORCE:-}" != "1" ]]; then
	exit 0
fi

tmp="$(mktemp -d /tmp/bothider-api-XXXXXX)"
trap 'rm -rf "$tmp"' EXIT
curl -fL --retry 3 -o "$tmp/bh.zip" \
	"https://github.com/XBribo/CS2-Bot-Hider/releases/download/${tag}/BotHider-Linux-${tag#v}.zip"
unzip -qo "$tmp/bh.zip" "addons/counterstrikesharp/shared/BotHiderApi/BotHiderApi.dll" -d "$tmp"
mkdir -p libs
cp -f "$tmp/addons/counterstrikesharp/shared/BotHiderApi/BotHiderApi.dll" "$dest"
echo "Fetched ${dest} from Bot-Hider ${tag}"
