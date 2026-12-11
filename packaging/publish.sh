#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
if [[ -x "${HOME}/.dotnet/dotnet" ]]; then
  export DOTNET_ROOT="${HOME}/.dotnet"
  export PATH="${HOME}/.dotnet:${PATH}"
fi

OUT="${ROOT}/artifacts/win-x64"
STAGE="${ROOT}/artifacts/stage/悬浮待办"
rm -rf "${OUT}" "${ROOT}/artifacts/stage"
dotnet publish src/XuanfuTodo.App/XuanfuTodo.App.csproj \
  -c Release \
  -r win-x64 \
  --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true \
  -p:DebugType=none \
  -p:DebugSymbols=false \
  -o "${OUT}"

mkdir -p "${STAGE}/data"
if command -v rsync >/dev/null 2>&1; then
  rsync -a --exclude '*.pdb' --exclude '*.xml' "${OUT}/" "${STAGE}/"
else
  cp -a "${OUT}/." "${STAGE}/"
  find "${STAGE}" -name '*.pdb' -delete
fi
cp "${ROOT}/AGENT.md" "${STAGE}/AGENT.md"
cp "${ROOT}/packaging/README.txt" "${STAGE}/README.txt"
cp "${ROOT}/packaging/defaults/todos.json" "${STAGE}/data/todos.json"
cp "${ROOT}/packaging/defaults/settings.json" "${STAGE}/data/settings.json"

SETUP="${ROOT}/artifacts/XuanfuTodo-v0.1.7-x64-setup.exe"
makensis -INPUTCHARSET UTF8 \
  -DSTAGE="${STAGE}" \
  -DOUT="${SETUP}" \
  "${ROOT}/packaging/xuanfu-todo.nsi"
python3 "${ROOT}/packaging/check-setup.py" "${SETUP}"
