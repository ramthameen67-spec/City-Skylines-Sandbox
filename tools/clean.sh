#!/bin/sh
# Deletes Unity caches and old builds
cd "$(dirname "$0")/.." && rm -rf Library Temp Logs obj Builds
