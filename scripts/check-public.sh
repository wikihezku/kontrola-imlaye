#!/bin/bash
# Fails if the tracked files hold Weqf data, keys, personal paths or e-mail addresses.
set -uo pipefail
cd "$(dirname "$0")/.."

status=0
fail() { echo "check-public: $1" >&2; status=1; }

files="$(git ls-files)"
bad="$(grep -E '(^|/)(ku_mezopotamya\.[a-z]+|[^/]*\.(xlsx|trans))$' <<< "$files" | grep -v '^tests/fixtures/weqf-sample/')"
[ -n "$bad" ] && fail "Weqf files: $bad"

pattern='BEGIN [A-Z ]*PRIVATE KEY|gh[pousr]_[A-Za-z0-9]{20,}|github_pat_|AKIA[0-9A-Z]{16}|xox[abp]-|[Cc]:\\Users\\|/Users/[a-z]|/home/[a-z]+/'
hits="$(git grep -n -I -E "$pattern" -- ':!scripts/check-public.sh')"
[ -n "$hits" ] && fail "keys or personal paths:"$'\n'"$hits"

mails="$(git grep -n -I -o -E '[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[a-z]{2,}' -- ':!engine/data' | grep -v -E 'noreply@|example\.(org|com)|@tools\.db\.svc\.wikimedia\.cloud')"
[ -n "$mails" ] && fail "e-mail addresses:"$'\n'"$mails"

[ "$status" = 0 ] && echo "check-public: nothing private found"
exit "$status"
