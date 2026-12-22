#!/bin/bash
set -eu
cd "$(dirname "$0")/.."
mkdir -p apps/android/src/main/res/raw
ffmpeg -loglevel error -y -f lavfi -i testsrc2=size=1280x720:rate=30 -frames:v 90 -pix_fmt yuv420p -c:v libx264 -preset veryfast -bf 0 -b:v 1M -threads 2 -movflags +faststart apps/android/src/main/res/raw/pattern.mp4
