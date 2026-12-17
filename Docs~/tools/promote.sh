#!/bin/bash
# Put the build that is at /next/ on the main address, byte for byte. Only after the owner says yes.
#   promote.sh <a clean checkout of gh-pages>    then look at the diff, commit and push to gh-pages
# /next/ stays the test version. /online/ and /teams/ only send old links to the main page.
# To go back: git revert the commit on gh-pages.
set -euo pipefail
cd "$1"
[ -f next/index.html ] && [ -d next/Build ]
from=$(git log -1 --format=%h -- next)
find . -mindepth 1 -maxdepth 1 ! -name .git ! -name .nojekyll ! -name next -exec rm -r {} +
cp -r next/. .
for mode in online teams; do
  mkdir -p $mode
  cat > $mode/index.html <<HTML
<!doctype html>
<html lang="en">
<head>
  <meta charset="utf-8">
  <title>Granny Crossing</title>
  <link rel="canonical" href="../">
  <script>
    const query = new URLSearchParams(location.search);
    if (!query.has('mode')) query.set('mode', '$mode');
    location.replace('../?' + query + location.hash);
  </script>
  <!-- for browsers where the script does not run -->
  <meta http-equiv="refresh" content="1; url=../?mode=$mode">
</head>
<body><a href="../?mode=$mode">Granny Crossing</a></body>
</html>
HTML
done
echo "The main address now holds /next/ as of $from"
