#!/usr/bin/env bash
# 현재 커밋의 GitHub Actions 실행이 끝날 때까지 기다린다.
# 통과하면 테스트 요약 줄을 출력하고 0을, 실패하면 실패 로그의 끝부분을 출력하고 1을 돌려준다.
set -euo pipefail

sha="$(git rev-parse HEAD)"
id=""
for _ in $(seq 1 30); do
  id="$(gh run list --commit "$sha" --event push --limit 1 --json databaseId --jq '.[0].databaseId // empty')"
  [ -n "$id" ] && break
  sleep 2
done

if [ -z "$id" ]; then
  echo "no workflow run found for $sha" >&2
  exit 2
fi

if gh run watch "$id" --exit-status --interval 10 >/dev/null; then
  gh run view "$id" --log | grep -E 'Passed!|Failed!|Test summary:' | tail -n 5 || true
  echo "run $id passed"
else
  gh run view "$id" --log-failed | tail -n 100
  exit 1
fi
