#!/bin/bash
# Put the build that is at /next/ on the main address, byte for byte. Only after the owner says yes.
#   promote.sh <a clean checkout of gh-pages>    then look at the diff, commit and push to gh-pages
# /next/ stays the test version. /online/ and /teams/ send old links to the home menu (redirect.html).
# To go back: git revert the commit on gh-pages.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
cd "$1"
[ -f next/index.html ] && [ -d next/Build ]
from=$(git log -1 --format=%h -- next)
find . -mindepth 1 -maxdepth 1 ! -name .git ! -name .nojekyll ! -name next -exec rm -r {} +
cp -r next/. .
for mode in online teams; do
  mkdir -p $mode
  cp "$here/redirect.html" $mode/index.html
done
echo "The main address now holds /next/ as of $from"
