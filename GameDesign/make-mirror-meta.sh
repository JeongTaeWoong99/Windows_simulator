#!/usr/bin/env bash
# Unity 미러 생성물에 빠진 .meta를 만든다 — Unity 없는 머신(CI 봇)용.
#
# 생성기는 .meta를 만들지 않는다. 새 테이블이 생기면 Unity 미러에 .cs·.bytes만 생기고
# .meta가 없어 Unity를 처음 연 사람마다 서로 다른 GUID가 생긴다. 봇이 한 번 만들어 커밋한다.
# 형식은 기존 형제 파일과 같다 (.cs = 두 줄 · .bytes = DefaultImporter).

set -euo pipefail

REPO_ROOT="$(dirname -- "$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)")"

new_guid() {
    od -An -tx1 -N16 /dev/urandom | tr -d ' \n'
}

while IFS= read -r file; do
    [ -f "$file.meta" ] && continue
    printf 'fileFormatVersion: 2\nguid: %s' "$(new_guid)" > "$file.meta"
    echo "  meta : ${file#"$REPO_ROOT"/}"
done < <(find "$REPO_ROOT/Assets/Scripts_Server/GameData" -type f -name '*.cs' | sort)

while IFS= read -r file; do
    [ -f "$file.meta" ] && continue
    printf 'fileFormatVersion: 2\nguid: %s\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n' \
        "$(new_guid)" > "$file.meta"
    echo "  meta : ${file#"$REPO_ROOT"/}"
done < <(find "$REPO_ROOT/Assets/StreamingAssets/Data" -maxdepth 1 -type f -name '*.bytes' | sort)
