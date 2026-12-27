#!/usr/bin/env bash
# film.sh <name> [quality 21] [ability ...]: all abilities one after the other into $MOTION_HOME/<name>.mp4, 60 pictures a second, with sound.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd); home=${MOTION_HOME:-/tmp/gacha-motion}; name=$1; quality=${2:-21}; shift; [ $# = 0 ] || shift
[ $# -gt 0 ] || set -- attack hurt skill arts true super win fall
parts="$home/parts/$name"; mkdir -p "$parts"; : > "$parts/list.txt"; from=0; i=0; all=()
scores=${MOTION_SCORES:-$here/scores/${MOTION_UNIT:-u01}}
for s in "$@"; do
  long=$(python3 -c "import json,sys;d=json.load(open(sys.argv[1]));print(d['length']+dict(arts=1.55,true=1.0,super=1.38).get((d.get('showcase') or {}).get('kind'),0))" "$scores/$s.json")
  n=$(python3 -c "print(round($long*60))"); a=0
  while [ "$a" -lt "$n" ]; do
    b=$((a+170)); [ "$b" -le "$n" ] || b=$n; f="$parts/$(printf %02d $i).mkv"; echo "file '$f'" >> "$parts/list.txt"
    "$here/run.sh" play.py part "$f" "$s" "$a" "$b" "$from" & all+=($!)
    while [ "$(jobs -rp | wc -l)" -ge "${MOTION_JOBS:-4}" ]; do sleep 1; done
    i=$((i+1)); a=$b
  done
  from=$(python3 -c "print($from+$long)")
done
bad=0; for one in "${all[@]}"; do wait "$one" || bad=1; done   # a plain "wait" would hide a part that failed
[ "$bad" = 0 ] || { echo "film.sh: a part failed, no film was made" >&2; exit 1; }
"$here/run.sh" sound.py "$parts/sound.wav" "$@"
ffmpeg -v error -y -f concat -safe 0 -i "$parts/list.txt" -i "$parts/sound.wav" -threads 2 -c:v libx264 -preset medium -crf "$quality" -pix_fmt yuv420p -c:a aac -b:a 160k -movflags +faststart -shortest "$home/$name.mp4"
ls -la "$home/$name.mp4"
