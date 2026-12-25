# shellcheck shell=bash
# The one place that says which Unity the build machines install. Addresses and checksums come from Unity's own release list:
# https://services.api.unity.com/unity/editor/release/v1/releases?version=6000.3.31f1&platform=LINUX
export UNITY_VERSION=6000.3.31f1
export UNITY_BASE=https://download.unity3d.com/download_unity/52445af23368
export UNITY_EDITOR_FILE=LinuxEditorInstaller/Unity-6000.3.31f1.tar.xz
export UNITY_EDITOR_MD5=PoV1uquSWG/BOOWZX4sMrQ==
export UNITY_ROOT="${UNITY_ROOT:-$HOME/unity-6000.3.31f1}"
