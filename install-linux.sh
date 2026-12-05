#!/bin/sh
# Downloads and installs the newest Orchestrion .deb (Debian / Ubuntu, amd64).
set -e
TMP="$(mktemp -d)"
curl -fL --progress-bar -o "$TMP/orchestrion_amd64.deb" https://media.githubusercontent.com/media/claude-cowork-unofficial/Orchestration/main/downloads/orchestrion_amd64.deb
sudo apt-get install -y "$TMP/orchestrion_amd64.deb"
rm -rf "$TMP"
echo "Done. Open Orchestrion from your app launcher, or type: orchestrion"
