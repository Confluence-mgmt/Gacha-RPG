#!/usr/bin/env bash
cd tools/art/post
t() { bash run.sh --test "$@" 2>&1 | grep -E "^FAIL:|^ERROR:|^Ran|^FAILED|^OK|^[A-Za-z]*Error" | cut -c1-230; }
L=tests.test_limits
P=tests.test_post.Post
echo "== whole"; t tests.test_limits tests.test_post
mut() { # name file old new tests
  local n=$1 f=$2 a=$3 b=$4; shift 4
  cp "$f" /tmp/keep; A="$a" B="$b" F="$f" python3 -c "
import os;p=os.environ['F'];s=open(p).read();a=os.environ['A'];assert a in s,a;open(p,'w').write(s.replace(a,os.environ['B'],1))" || return
  echo "== $n"; t "$@"; cp /tmp/keep "$f"; }
mut lost_share settings.json '"foot_lost_share": 0.34' '"foot_lost_share": 1.0' $L
mut foot_match settings.json '"foot_match": 0.6' '"foot_match": 0' $L
mut nearest artpost/align.py '0.15 * np.hypot' '0.0 * np.hypot' $L
mut soft_edge settings.json '"soft_edge_px": 3.5' '"soft_edge_px": 5.5' $L
mut own_ground artpost/align.py 'covered & (ground' '(ground' $L
mut no_core artpost/cutout.py 'alpha[core] = 1' 'pass' $P.test_costume_colors_come_out_as_they_went_in
mut no_compare artpost/run.py '        refuse_changed_colors(still, first)' '        pass' $P.test_a_still_that_cutting_changes_is_refused
mut no_jump artpost/align.py 'worst = max(worst, float(np.hypot(x, y)))' 'pass' $P.test_a_figure_that_jumps_for_a_moment_is_caught
mut exit3 artpost/__main__.py "$(grep -oE 'exit\(3\)|return 3' artpost/__main__.py | head -1)" "$(grep -oE 'exit\(3\)|return 3' artpost/__main__.py | head -1 | tr 3 1)" $P.test_a_fault_of_our_own_is_exit_3
mut no_slope artpost/cutout.py 'if seen.sum() < 50: return' 'if True: return' $L
mut json_last artpost/pack.py ', key=lambda n: n == "animation.json"' '' $L
