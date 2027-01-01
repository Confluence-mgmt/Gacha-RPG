#!/usr/bin/env bash
# Applies the project settings and runs all tests inside Unity. What the first real run proved: client/README.md.
#   client/ci/unity-tests.sh             the settings, then every test but those that make pictures, without any drawing
#   client/ci/unity-tests.sh pictures    the tests that make pictures of the screens, on a machine that draws: Tests/Captures.cs
#                                        of the UiKit. They go to client/Build/captures, for ci/pictures.py and ci/handover.py
#   client/ci/unity-tests.sh phone       the settings, then game.apk and game.aab for tests, into client/Build/phone: .github/workflows/phone.yml.
#                                        NUMBER is the number of the build, SERVER the address of the server, empty for none
#   client/ci/unity-tests.sh linux       the settings, then the same test build for Linux, into client/Build/linux: .github/workflows/robot.yml. NUMBER as above
# The reports stay in client/Build/tests, for ci/handover.py. The logs do not: they are not public.
set -euo pipefail
what=${1:-tests}
case $what in tests | pictures) ;; phone | linux) : "${NUMBER:?unity: which build is it}" ;; *) echo "unity: tests, pictures, phone or linux, not $what"; exit 2 ;; esac
cd "$(dirname "$0")/.."
. ci/versions.sh
log=$(mktemp -d)
mkdir -p Build/tests Library
# What the last lines of a run say: each suite of tests with its end, and how many tests passed of how many there are. In Library, which Git and
# ci/handover.py leave alone: the step for the pictures and ci/pictures.py say it once more.
said=Library/suites.txt
[ "$what" != tests ] || rm -f "$said"
plan=() told=
declare -A end_of=() words_of=() out_of=() last_log=() holds=() # holds: the assemblies of a call that several share
# ended <suite> <kind> [words] [tests that were left out]. whole: it ran to its end, also when tests are red. without: all but some. short: its report does not hold all. open: what began is counted. cut, none: no more is known.
ended() { end_of[$1]=$2 words_of[$1]=${3:-} out_of[$1]=${4:-0}; }
tell() {
  [ -z "$told" ] && [ "${#plan[@]}" -gt 0 ] || return 0
  told=yes
  local name
  for name in "${plan[@]}"; do printf '%s\t%s\t%s\t%s\t%s\t%s\n' "$name" "${end_of[$name]:-none}" "${words_of[$name]:-had no turn}" "${out_of[$name]:-0}" "$log/${last_log[$name]:-none}" "${holds[$name]:-}"; done > "$log/suites"
  if [ "$what" = pictures ]; then
    [ -f "$said" ] || echo "unity: NOTHING is known of the tests before the pictures" > "$said"
    cat "$said"
  fi
  python3 -I - "$log/suites" "$([ "$what" = pictures ] && echo pictures || echo unity)" <<'P' 2>&1 | python3 -I ci/redact.py > "$log/told" || red=1
import re, sys, xml.etree.ElementTree as ET
whole = passed = there = 0
more, missing, shared = False, [], []
rows = [line.rstrip("\n").split("\t") for line in open(sys.argv[1], encoding="utf-8")]
for name, kind, words, out, log, holds in rows:
    # Of the calls for the pictures only those that did not finish: the others would be many lines of names.
    if ";" in holds and (kind != "whole" or sys.argv[2] == "unity"): shared.append(f"{sys.argv[2]}: {name} is {holds.replace(';', ', ')}")
    if kind in ("whole", "without", "short"):
        try:
            root = ET.parse(log + ".xml").getroot()
            good, every = int(root.get("passed", 0)), int(root.get("total") or sum(int(root.get(k, 0)) for k in ("passed", "failed", "skipped", "inconclusive")))
        except (OSError, ValueError, ET.ParseError): kind, words = "open", "its report cannot be read."
        else:
            asked = re.findall(r"^tests there are: (\d+)$", open(log, encoding="utf-8", errors="replace").read(), re.M)
            passed, there, more = passed + good, there + max(every, int(asked[-1]) if asked else 0) + int(out), more or not asked
            if kind == "whole": whole += 1; continue
    if kind not in ("without", "short"):
        try: text = open(log, encoding="utf-8", errors="replace").read()
        except OSError: text = ""
        began, known = len(re.findall(r"^test begins: ", text, re.M)), re.findall(r"^tests there are: (\d+)$", text, re.M)
        there += int(known[-1]) if known else began
        more = more or not known
        if kind == "open": words += f" {began} of its {known[-1] if known else 'unknown number of'} tests began"
    missing.append(f"{sys.argv[2]}: NOT to its end: {name}, {words}")
print(f"{sys.argv[2]}: {whole} of {len(rows)} suites ran to their end, {passed} of {'more than ' if more else ''}{there} tests passed", *shared, *missing, sep="\n")
P
  cat "$log/told"
  cat "$log/told" >> "$said"
}
# Every run prints these, and they mean nothing: no sound card, and packages with "Exceptions" in a file name. Whole lines only, so
# a real error that Unity writes behind one of them is still shown.
noise="ALSA lib [a-z]+\.c:[0-9]+:\([a-z_]+\) (function [a-z_]+ returned error|Evaluate error|error evaluating [a-z]+)(: No such file or directory)?|Start importing Packages/[A-Za-z0-9./_-]+Exceptions\.json using Guid\([0-9a-f]+\) \(TextScriptImporter\) -> \(artifact id: '[0-9a-f]+'\) in [0-9.e-]+ seconds"
# With a screen it also lists what OpenGL can do, on lines of many thousand letters, and "error" is in some of the names.
noise="$noise|(GLX Extensions: )?[A-Za-z0-9_ ]*GLX?_(ARB|EXT)_[A-Za-z0-9_ ]*( \(cut\))?"
# How Unity draws, how long a call may take, and how often it starts again without a test that hung.
draw=(-nographics) longest=240 most=3
# After so many seconds nothing new starts, not even once more without a test that hung. Null: always.
latest=
# Whatever cuts this script off, no Unity lives on: the licence goes back next, and a living Unity would still use it. GitHub sends INT, 7.5 s
# later TERM and 2.5 s later the end, and only to the process of the step itself, so the workflow starts this one with "exec":
# https://docs.github.com/en/actions/reference/workflows-and-actions/workflow-cancellation
running= screen= stacks=
ending() {
  trap '' INT TERM
  if [ "$running" ] && kill -0 "$running" 2> /dev/null; then
    echo "unity: cut off, so the running Unity is ended"
    kill "$running" 2> /dev/null || true
    for _ in $(seq 25); do kill -0 "$running" 2> /dev/null || break; sleep 0.2; done
    kill -9 "$running" 2> /dev/null || true
    wait "$running" 2> /dev/null || true
  fi
  [ -z "$stacks" ] || kill -- "-$stacks" 2> /dev/null || true
  [ -z "$screen" ] || { kill "$screen" 2> /dev/null && wait "$screen" 2> /dev/null || true; }
  tell || true
}
trap ending EXIT
trap 'exit 130' INT
trap 'exit 143' TERM
# Seconds. A normal call takes less than one minute. What hangs says where it stands and is ended, so that the licence goes back.
# Unity itself can hang on its way to the first test, which comes after about 15 s (run 52031110486: its main thread opens the empty scene of the
# test runner and never comes back). That is seen after two minutes and not only at the limit. Then $early is yes.
early=
# A call that still begins tests when its time is up is slow and does not hang. Then $at_work is yes. No test takes $quiet seconds: the longest took 63.
at_work= quiet=${UNITY_QUIET:-100}
begun() { grep -c '^test begins: ' "$log/$1" 2> /dev/null || true; }
run() {
  local name=$1 limit=${UNITY_LIMIT:-$2} code=0 hung= pid; shift 2
  "$UNITY_ROOT/Editor/Unity" -batchmode "${draw[@]}" -projectPath "$PWD" -logFile "$log/$name" "$@" > "$log/$name.out" 2>&1 & pid=$!
  running=$pid
  local began=$SECONDS end=$((SECONDS + limit)) first= before=
  early= at_work=
  [[ " $* " != *" -runTests "* ]] || first=$((SECONDS + ${UNITY_FIRST:-120}))
  while kill -0 "$pid" 2> /dev/null; do
    if [ -z "$before" ] && [ "$SECONDS" -ge $((end - quiet)) ]; then before=$(begun "$name"); before=${before:-0}; fi
    if [ "$SECONDS" -ge "$end" ]; then
      hung=yes
      local now; now=$(begun "$name")
      [ "${now:-0}" -le "${before:-0}" ] || at_work=yes
      break
    fi
    if [ "$first" ] && [ "$SECONDS" -ge "$first" ]; then
      first=
      grep -q '^test begins: ' "$log/$name" 2> /dev/null || { hung=yes early=yes; break; }
    fi
    sleep 0.2
  done
  if [ "$hung" ]; then
    if [ "$early" ]; then echo "unity: $name began no test within ${UNITY_FIRST:-120}s. Its stacks:"; else echo "unity: $name did not end within ${limit}s. Its stacks:"; fi
    # Behind, and waited for: only so a signal is heard at once and not after minutes. -m: a group of its own, to end it whole.
    set -m
    { bash ci/stacks.sh "$pid" "$log/$name.out" 2>&1 | python3 -I ci/redact.py; } & stacks=$!
    set +m
    wait "$stacks" || echo "unity: no stacks, or the filter failed"
    stacks=
    stop "$pid"
  fi
  wait "$pid" 2> /dev/null || code=$?
  running=
  echo $((SECONDS - began)) > "$log/$name.took"
  [ -z "$hung" ] || code=124
  # A group that grows meets its limit one day on a slow machine, and that looks like a test that hangs (run 52299310318: 232 s of 240 on a quick one before).
  # GitHub shows this line on the page of the run, also of a green one.
  if [ -z "$hung" ] && [[ " $* " = *" -runTests "* ]] && [ $(((SECONDS - began) * 4)) -gt $((limit * 3)) ]; then
    echo "::warning::$name took $((SECONDS - began)) s of the $limit s that it may. Make its work smaller, before it is cut off"
  fi
  python3 -I ci/redact.py < "$log/$name" > "$log/$name.shown" || { echo "unity: no log of $name, or the filter failed"; code=1; }
  grep -vxE "$noise" "$log/$name.shown" | grep -E 'error|Exception|warning CS|project setup|Could not create texture|[Ff]ailed to import|Import Error' | sort -u | head -n 60 || true
  if [ "$code" = 124 ] || [ "$code" = 137 ]; then
    [ "$hung" ] || echo "unity: $name was killed, and not by us: the machine does that when its memory is full"
    # Editor/Tests/SaysWhichTest.cs writes a line at the start of each test.
    last=$(sed -n 's/^test begins: \([A-Za-z0-9_.]*\)$/\1/p' "$log/$name.shown" | tail -n 1)
    echo "unity: the last test that began in $name: ${last:-none}"
    tail -n 150 "$log/$name.shown"
  elif [ "$code" != 0 ] && [ ! -f "$log/$name.xml" ] && { [ "$code" -gt 128 ] || grep -qE 'Obtained [0-9]+ stack frames' "$log/$name.shown"; }; then
    last=$(sed -n 's/^test begins: \([A-Za-z0-9_.]*\)$/\1/p' "$log/$name.shown" | tail -n 1)
    crashed=yes
    echo "unity: $name CRASHED ($code). The last test that began: ${last:-none}"
    # The first stack is the one that broke. Only its beginning: the rest is the test runner.
    { grep -m 1 -A 20 -E 'Obtained [0-9]+ stack frames' "$log/$name.shown" || tail -n 60 "$log/$name.shown"; } | cut -c 1-300
  fi
  echo "unity: $name ended with $code"
  return $code
}
stop() {
  kill "$1" 2> /dev/null || true
  for _ in $(seq 40); do kill -0 "$1" 2> /dev/null || break; sleep 0.5; done
  kill -9 "$1" 2> /dev/null || true
  # What a cut off run leaves would be in the way of the next: the scene of the test runner and the state of the editor.
  mkdir "$log/left.$1"
  for left in Assets/InitTestScene*.unity Assets/InitTestScene*.unity.meta Temp; do [ ! -e "$left" ] || mv "$left" "$log/left.$1/"; done
}
# tests <name> <what Unity is told...>. One test that hangs must not hide the others: they run again without it, $most times at most.
# A Unity that hangs before any test says nothing about them: it starts once more, and only a second time is red.
# The same when its own build program breaks off before any test (run 52478111395, 3 s after the start, 45 other calls were well). Only with
# these words, without a report and without an error of the compiler: all else is red at once.
broke_off() {
  [ ! -f "$log/$1.xml" ] && grep -qxF 'Internal build system error. Request cancelled while reading the binlog.' "$log/$1" \
    && ! grep -qE '^test begins: |error CS[0-9]+' "$log/$1"
}
# Nobody knows yet why it does, so the log keeps what could tell: whether an older build program still lives, and whether there was room.
# Names of programs only, never the words of a call, and all that are ours: the one that matters is a small one. The end of the log went
# through redact.py. It can reach back to the licence, which says nothing here, so those lines stay out.
around() {
  echo "unity: what else is alive:"; ps -u "$(id -u)" -o pid,ppid,etimes,rss,stat,comm --sort=-rss || true
  echo "unity: memory and disk:"; free -m || true; df -h "$PWD" "$log" || true
  echo "unity: the end of its log:"; tail -n 100 "$log/$1.shown" | grep -viE 'licen[cs]|binding|user ?name' || true
}
red=0
late() { [ "$latest" ] && [ "$SECONDS" -ge "$latest" ]; }
tests() {
  local name=$1 suite=$1 again=0 without= code last anew= number=0 crashed minus= slow=0; shift
  while :; do
    code=0 last= crashed=
    ended "$suite" cut "cut off with the whole run"
    last_log[$suite]=$name
    run "$name" "$longest" -runTests -testResults "$log/$name.xml" "$@" ${without:+-testFilter "$without"} || code=$?
    if [ "$early" ] && [ -z "$anew" ] && ! late; then
      # GitHub shows this line on the page of the run, also of a green one.
      echo "::warning::Unity hung before any test of ${name%-again*} and was started once more"
      anew=yes number=$((number + 1)); name="${name%-again*}-again$number"
      echo "unity: it hung by itself before any test, so it starts once more"
      continue
    fi
    if [ "$code" != 0 ] && [ "$code" != 124 ] && [ -z "$anew" ] && ! late && broke_off "$name"; then
      echo "::warning::Unity's own build program broke off before any test of ${name%-again*} and was started once more"
      around "$name"
      anew=yes number=$((number + 1)); name="${name%-again*}-again$number"
      echo "unity: no test had begun, so it starts once more"
      continue
    fi
    [ "$code" = 0 ] || red=1
    [ ! -f "$log/$name.xml" ] || cp "$log/$name.xml" "Build/tests/$name.xml"
    if [ "$code" != 124 ]; then
      if [ "$crashed" ]; then ended "$suite" open "crashed at ${last:-its start}."
      elif [ ! -f "$log/$name.xml" ]; then
        red=1
        echo "unity: $name left no report"
        ended "$suite" open "ended with $code and left no report."
      else
        read_report "$log/$name.xml" || red=1
        local short; short=$(missed "$log/$name")
        if [ "$short" ]; then
          red=1
          echo "unity: $name $short"
          ended "$suite" short "${minus:+$minus. It }$short" "$again"
          return 0
        fi
        if [ "$minus" ]; then ended "$suite" without "$minus" "$again"; else ended "$suite" whole; fi
      fi
      return 0
    fi
    if [ -z "$last" ]; then ended "$suite" open "began no test before its time was up."; return 0; fi
    if late; then
      echo "unity: $name: it is late. What comes after $last did not run"
      ended "$suite" open "cut off at $last, too late to start once more."
      return 0
    fi
    # Once more would only cost the time of the others (runs 53144817603 and 53160447976: four times 240 s).
    [ -z "$at_work" ] || slow=$((slow + 1))
    if [ "$slow" = 2 ]; then
      echo "unity: $name: cut off at work twice. It is slow and does not hang. What comes after $last did not run"
      ended "$suite" open "cut off twice at work, the last time at $last."
      return 0
    fi
    if [ "$again" = "$most" ]; then
      echo "unity: $name: too many hang. What comes after $last did not run"
      ended "$suite" open "cut off $((again + 1)) times, the last time at $last."
      return 0
    fi
    minus="${minus:+$minus, and }without $last, $([ "$at_work" ] && echo "at which its time was up" || echo "which hung")"
    # Regular expressions, and ! means without: the test framework's reference-command-line.md.
    without="${without:+$without;}!^${last//./\\.}(\\(|\$)"
    again=$((again + 1)) number=$((number + 1)); name="${name%-again*}-again$number"
    echo "unity: once more without $last"
  done
}
# missed <log>: says so when the report beside it does not hold as many tests as the call was asked to run (Editor/Tests/SaysWhichTest.cs counts them in
# Unity). A test that fell out on the way is red for nobody, and the rest looks whole. Without that line nobody can tell, so that is a fault too.
missed() {
  local asked got
  asked=$(sed -n 's/^tests there are: \([0-9][0-9]*\)$/\1/p' "$1" | tail -n 1)
  [ "$asked" ] || { echo "does not say how many tests it was asked to run"; return 0; }
  got=$(python3 -I -c 'import sys, xml.etree.ElementTree as ET
r = ET.parse(sys.argv[1]).getroot()
print(r.get("total") or sum(int(r.get(k, 0)) for k in ("passed", "failed", "skipped", "inconclusive")))' "$1.xml" 2> /dev/null) || return 0 # broken: read_report said so
  [ "$got" = "$asked" ] || echo "reported $got of the $asked tests that it was asked to run"
}
# A run without tests also ends well, so the report must name some.
read_report() {
  python3 -I - "$1" <<'P' 2>&1 | python3 -I ci/redact.py
import sys, xml.etree.ElementTree as ET
root = ET.parse(sys.argv[1]).getroot()
# Whole lines only: redact.py cannot know half a value. It cuts long lines itself.
traces = set()
for case in root.iter("test-case"):
    print(case.get("result"), case.get("fullname"), *(case.findtext("failure/message") or "").strip().splitlines()[:40], sep="\n  ")
    # Where it happened. One fault often fails many tests: each way there is told once.
    trace = (case.findtext("failure/stack-trace") or "").strip()
    if trace and trace not in traces and len(traces) < 8:
        traces.add(trace); print("  where:", *trace.splitlines()[:14], sep="\n    ")
if root.get("failed") != "0" or int(root.get("passed", 0)) < 1: sys.exit("unity: tests FAILED")
P
}
# A screen for Unity without a screen or a graphics card. Mesa draws with the processor (llvmpipe, OpenGL 4.5), into an X server that
# keeps its picture in memory: https://docs.mesa3d.org/drivers/llvmpipe.html. Only Ubuntu's own packages, whose signature apt checks. They have
# no fixed version here: Ubuntu keeps only the newest one of a package. Why not Vulkan: client/README.md.
screen() {
  local packages=(xvfb libgl1-mesa-dri mesa-utils) said root=()
  [ "$(id -u)" = 0 ] || root=(sudo -n)
  if ! command -v Xvfb > /dev/null || ! command -v glxinfo > /dev/null; then
    { "${root[@]}" timeout 60 apt-get update -q && "${root[@]}" timeout 180 apt-get install -y -q --no-install-recommends "${packages[@]}"; } > "$log/apt" 2>&1 \
      || { tail -n 20 "$log/apt"; echo "pictures: Ubuntu's packages ${packages[*]} could not be installed"; return 1; }
  fi
  # It takes the first free number and says it. Nobody but this machine can reach it.
  Xvfb -displayfd 3 -screen 0 1280x1024x24 -nolisten tcp -noreset 3> "$log/display" > "$log/xvfb" 2>&1 & screen=$!
  for _ in $(seq 100); do [ -s "$log/display" ] && break; kill -0 "$screen" 2> /dev/null || break; sleep 0.1; done
  [ -s "$log/display" ] || { tail -n 20 "$log/xvfb"; echo "pictures: the X server (Xvfb) did not start"; return 1; }
  export DISPLAY=":$(cat "$log/display")" LIBGL_ALWAYS_SOFTWARE=true GALLIUM_DRIVER=llvmpipe
  said=$(timeout 30 glxinfo -B 2>&1) || true
  grep -E '^OpenGL (renderer|core profile version)' <<< "$said" || { echo "$said" | tail -n 20; echo "pictures: Mesa gives no OpenGL"; return 1; }
  # What the 2D renderer of URP may ask for in Unity 6.
  grep -qE '^OpenGL core profile version string: 4\.[5-9]' <<< "$said" || { echo "pictures: this OpenGL is older than 4.5"; return 1; }
}
# The test assemblies that are not for the editor alone: each gets a call of its own, so one that crashes does not take the others with it.
grep -rlF UNITY_INCLUDE_TESTS --include='*.asmdef' Assets | xargs -r grep -LE '"includePlatforms": *\[ *"Editor" *\]' | sort > "$log/assemblies"
[ -s "$log/assemblies" ] || { echo "unity: no test assemblies found"; exit 1; }
if [ "$what" = pictures ]; then
  # A call that hangs starts only once more: the other tests are done, and the licence waits to go back.
  draw=(-force-glcore) longest=420 most=1 latest=${UNITY_LATEST:-1620} unmade=()
  export GAME_PICTURES=1
  # Each start of Unity costs 14 to 19 s, so assemblies share a call, by the list with ";" that Unity takes. Not all in one: that met the limit
  # of a call, and one that crashes takes with it what is in the same call. So as many as fit into twenty tests.
  calls=() full=0 number=0
  while read -r file <&3; do
    draws=$({ grep -rhoF 'Category(Captures.Category)]' --include='*.cs' "$(dirname "$file")" || true; } | wc -l)
    [ "$draws" -gt 0 ] || continue
    assembly=$(basename "$file" .asmdef)
    if [ "${#calls[@]}" = 0 ] || [ $((full + draws)) -gt 20 ]; then calls+=("$assembly") full=$draws; else calls[-1]+=";$assembly" full=$((full + draws)); fi
  done 3< "$log/assemblies"
  for call in "${calls[@]}"; do name=PlayMode-Pictures-$((${#plan[@]} + 1)); plan+=("$name"); holds[$name]=$call; done
  screen || { echo "pictures: RED, Unity was not started"; exit 1; }
  for call in "${calls[@]}"; do
    if late; then unmade+=(${call//;/ }); continue; fi
    number=$((number + 1))
    echo "pictures: PlayMode-Pictures-$number is ${call//;/ }"
    tests "PlayMode-Pictures-$number" -testPlatform PlayMode -assemblyNames "$call" -testCategory Pictures
  done
  [ "${#unmade[@]}" = 0 ] || { echo "pictures: after ${latest}s nothing new starts. Left out: ${unmade[*]}"; red=1; }
  [ "${#calls[@]}" -gt 0 ] || { echo "pictures: RED, no test makes any"; exit 1; }
  # What Unity itself says it draws with. Null Device: it does not.
  grep -hE '^ *(Renderer|Version): ' "$log"/PlayMode-Pictures*.shown | sort -u | head -n 4 || true
  # Where its own time went: Tests/TestGlass.cs of the UiKit. The rest of the seconds is Unity's start and putting up the screens.
  # It counts on within a call, so the last line of each says all.
  for shown in "$log"/PlayMode-Pictures*.shown; do grep -hE '^pictures time: ' "$shown" | tail -n 1 | sed "s/\$/, $(basename "$shown" .shown)/" || true; done
  python3 -I - "$latest" "$SECONDS" "$log"/PlayMode-Pictures-*.xml <<'P' 2>&1 | python3 -I ci/redact.py || echo "pictures: what a screen costs is not known: its report cannot be read"
import os, sys, xml.etree.ElementTree as ET
latest, now, files = int(sys.argv[1]), int(sys.argv[2]), [f for f in sys.argv[3:] if os.path.exists(f)]
took = [(float(c.get("duration") or 0), c.get("fullname").rpartition(".")[2]) for f in files for c in ET.parse(f).getroot().iter("test-case") if c.get("result") == "Passed"]
gallery = sum(s for s, name in took if name.startswith("Gallery("))
screens = [t for t in took if t[0] > 0 and not t[1].startswith("Gallery(")]
if not screens: sys.exit(print("pictures: what a screen costs is not known: no screen was drawn"))
cost, dearest = sum(s for s, _ in screens) / len(screens), max(screens)
print(f"pictures: a screen costs {cost:.1f} s in all its sizes ({len(screens)} screens, the dearest {dearest[0]:.1f} s: {dearest[1]}), the gallery {gallery:.0f} s, {len(files)} start{'s' * (len(files) != 1)} of Unity")
# The same prices that NoPictureIsLeftOut counts with, so that whoever corrects them reads them here. A start: what a call took beside its tests.
calls = [[l.replace(",", "").split() for l in open(f.removesuffix("xml") + "shown", errors="replace") if l.startswith("pictures price: ")] for f in files]
mean = lambda all: sum(all) / len(all)
for kind in ("page", "fight"):
    each = [l for call in calls for l in call if l[2] == kind]
    if not each: continue
    parts = ", ".join(f"{part} {mean([float(l[i + 1]) for l in each]):.1f}" for i, part in enumerate(each[0]) if i > 5 and i % 2 == 0)
    print(f"pictures: measured, a {kind} {mean([float(l[3]) for l in each]):.1f} s ({len(each)} of them): {parts}")
if any(calls): print(f"pictures: measured, the first screen of a call {mean([float(call[0][3]) for call in calls if call]):.1f} s")
if gallery: print("pictures: measured, the gallery " + " + ".join(f"{s:.0f}" for s, name in took if name.startswith("Gallery(")) + " s")
starts = [int(open(f.removesuffix("xml") + "took").read()) - sum(float(c.get("duration") or 0) for c in ET.parse(f).getroot().iter("test-case")) for f in files]
print(f"pictures: measured, a start {sum(starts) / len(starts):.1f} s, the longest {max(starts):.1f}")
print(f"pictures: room for {max(0, int((latest - now) / cost))} screens more: nothing new starts after {latest} s")
P
  echo "pictures: $(find Build/captures -name picture.png 2> /dev/null | wc -l) made in $SECONDS s"
  tell
  [ "$red" = 0 ] || { echo "pictures: RED. The other tests ended before, in their own step"; exit 1; }
  exit 0
fi
# Made before anything can go wrong: whatever ends this step early, the last lines name what had no turn.
if [ "$what" = tests ]; then
  # Each start of Unity costs about 18 s beside its tests. These need no scene and nothing of Unity's own, and share one: without Unity all of them run in
  # one process too. Whoever gets a test that needs a scene leaves this list: UnityTestsScriptTests.OnlySuitesWithoutAnySceneShareACall.
  together="Game.Menu.Tests Game.Net.Tests Game.PlayerNameScreen.Tests Game.Robot.Tests Game.SignIn.Tests" shared=
  calls=()
  while read -r file <&3; do
    assembly=$(basename "$file" .asmdef)
    if [[ " $together " = *" $assembly "* ]]; then shared+="${shared:+;}$assembly"; else calls+=("$assembly"); fi
  done 3< "$log/assemblies"
  plan=(EditMode "${calls[@]/#/PlayMode-}")
  [ -z "$shared" ] || { calls+=("$shared"); plan+=(PlayMode-Together); holds[PlayMode-Together]=$shared; }
fi
# Unity takes in a pointer of Git LFS without a loud word, and then no screen has a picture.
pointers=$(grep -rlaE --include='*.png' '^version https://git-lfs' Assets || true)
[ -z "$pointers" ] || { head -n 5 <<< "$pointers"; echo "unity: RED, $(wc -l <<< "$pointers") pictures are only pointers. Git LFS did not bring them"; exit 1; }
if [ "$what" = phone ]; then
  # The machine has an SDK of its own. Unity takes the one that tools/phone/install-android.sh put beside it, and so must all that it starts.
  unset ANDROID_HOME ANDROID_SDK_ROOT ANDROID_NDK ANDROID_NDK_HOME ANDROID_NDK_ROOT ANDROID_NDK_LATEST_HOME JAVA_HOME
  # -buildTarget: a call without a window cannot change it later. The first one also makes every picture ready for Android.
  run settings 1800 -quit -buildTarget Android -executeMethod Game.Editor.ProjectSetup.Apply || exit 1
  # Two calls, so that a fault in the second does not cost the first. That one is what somebody waits for.
  for file in apk aab; do
    limit=3600; [ "$file" = apk ] || limit=1800
    run "$file" "$limit" -quit -buildTarget Android -executeMethod Game.Editor.ClientBuild.Android -out "$PWD/Build/phone" -kind test -as "$file" -number "$NUMBER" ${SERVER:+-server "$SERVER"} \
      || { echo "unity: the end of its log:"; tail -n 200 "$log/$file.shown"; echo "unity: RED, no game.$file"; exit 1; }
    [ -s "Build/phone/game.$file" ] || { echo "unity: RED, Unity ended well and there is no game.$file"; exit 1; }
    echo "unity: game.$file is there after $SECONDS s, $(du -h "Build/phone/game.$file" | cut -f1)"
  done
  exit 0
fi
if [ "$what" = linux ]; then
  # Unity's editor for Linux has all it needs for this target: nothing is installed for it.
  run settings 1200 -quit -buildTarget StandaloneLinux64 -executeMethod Game.Editor.ProjectSetup.Apply || exit 1
  run linux 2400 -quit -buildTarget StandaloneLinux64 -executeMethod Game.Editor.ClientBuild.Linux -out "$PWD/Build/linux" -kind test -as linux -number "$NUMBER" \
    || { echo "unity: the end of its log:"; tail -n 200 "$log/linux.shown"; echo "unity: RED, no game for Linux"; exit 1; }
  [ -s Build/linux/game.x86_64 ] || { echo "unity: RED, Unity ended well and there is no game.x86_64"; exit 1; }
  echo "unity: the game for Linux is there after $SECONDS s, $(du -sh Build/linux | cut -f1)"
  exit 0
fi
run settings 600 -quit -executeMethod Game.Editor.ProjectSetup.Apply || exit 1
tests EditMode -testPlatform EditMode
for call in "${calls[@]}"; do
  name=PlayMode-$call
  [ "$call" != "$shared" ] || { name=PlayMode-Together; echo "unity: $name is ${call//;/ }"; }
  # Those that make pictures run where Unity draws. Until run 52004880640 they ran here too, 318 s, only to put up the same screens.
  tests "$name" -testPlatform PlayMode -assemblyNames "$call" -testCategory '!Pictures'
done
tell
[ "$red" = 0 ] || { echo "unity: RED"; exit 1; }
