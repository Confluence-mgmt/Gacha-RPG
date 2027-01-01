#!/usr/bin/env bash
# Plays the real app for Linux from the first tap, films it and listens: tools/robot/README.md
exec python3 "$(dirname "$0")/play.py" "$@"
