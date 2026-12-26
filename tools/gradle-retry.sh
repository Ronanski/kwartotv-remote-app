#!/usr/bin/env bash
# Runs ./gradlew with the given arguments. Tries again (3 times in all) only when a download was refused or cut off,
# never for a failed test or a code error.
set -o pipefail
log=$(mktemp)
for try in 1 2 3; do
  ./gradlew --no-daemon "$@" 2>&1 | tee "$log" && exit 0
  grep -qE "Could not (GET|HEAD|download|resolve)|status code (429|5[0-9][0-9])|Read timed out|Connection reset" "$log" || exit 1
  [ "$try" = 3 ] && exit 1
  echo "Download problem, not a test failure: trying again in $((try * 60)) s"
  sleep $((try * 60))
done
