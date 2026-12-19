#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
out=$(mktemp -d)
trap 'rm -rf "$out"' EXIT
g++ --version | head -n 1
openssl version
ffmpeg -version | head -n 1
g++ -std=c++20 -Icore -Icore/include -Wall -Wextra -Werror -fsanitize=address,undefined -no-pie core/policy.cpp tests/policy.cpp -o "$out/check"
ASAN_OPTIONS=detect_leaks=0 UBSAN_OPTIONS=halt_on_error=1 "$out/check"
g++ -std=c++20 -Icore -Icore/include -shared -fPIC -O2 core/policy.cpp -o "$out/policy.so"
python3 tests/loopback.py "$out/policy.so"
