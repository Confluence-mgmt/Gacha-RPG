#!/usr/bin/env bash
bash tools/art/post/run.sh --test tests.test_limits tests.test_post 2>&1 | grep -E "\.\.\. ?$|FAIL|Error|line [0-9]+, in test|Ran|FAILED|^OK" | cut -c1-420
