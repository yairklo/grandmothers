#!/usr/bin/env bash
# Compile-checks Assets/Scripts against UnityEngine 2021.3 reference assemblies. Needs: dotnet SDK 6+ and internet for NuGet.
set -euo pipefail
cd "$(dirname "$0")"
CACHE=../.cache
VERSION=2021.3.33   # newest 2021.3 on NuGet; the project itself is 2021.3.12f1 (APIs used here exist in both)
if [ ! -f "$CACHE/unity-modules/UnityEngine.CoreModule.dll" ]; then
  mkdir -p "$CACHE/pkg" "$CACHE/unity-modules"
  curl -fsSL -o "$CACHE/unityengine.modules.nupkg" "https://api.nuget.org/v3-flatcontainer/unityengine.modules/$VERSION/unityengine.modules.$VERSION.nupkg"
  unzip -q -o "$CACHE/unityengine.modules.nupkg" -d "$CACHE/pkg"
  # NuGet packages can store entries with no permission bits; make them readable for non-root users (CI runners).
  chmod -R u+rwX "$CACHE/pkg"
  cp "$CACHE"/pkg/lib/net45/*.dll "$CACHE/unity-modules/"
fi
dotnet build CompileCheck.csproj -nologo -v q -clp:NoSummary "$@"
echo "COMPILE CHECK OK"
