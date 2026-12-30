#!/bin/sh
# Usage: UNITY=/path/to/Unity sh tools/build_apk.sh
"$UNITY" -batchmode -quit -projectPath "$(cd "$(dirname "$0")/.." && pwd)" -buildTarget Android -executeMethod BuildApk.Build -logFile build.log
