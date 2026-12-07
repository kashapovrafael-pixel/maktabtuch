#!/bin/bash
# Сборка cloudflared (доступ из дома) под Android: arm64, armv7 и x86_64 (для эмулятора).
# Результат: android/app/src/main/jniLibs/<abi>/libcloudflared.so
set -euo pipefail
TAG="$1"
OUT="$(pwd)/android/app/src/main/jniLibs"
NDK="${ANDROID_NDK_LATEST_HOME:-$ANDROID_NDK_HOME}"
TC="$NDK/toolchains/llvm/prebuilt/linux-x86_64/bin"
git clone --depth 1 -b "$TAG" https://github.com/cloudflare/cloudflared.git /tmp/cloudflared
cd /tmp/cloudflared
build() { # abi goarch cc [goarm]
  mkdir -p "$OUT/$1"
  env GOOS=android GOARCH="$2" GOARM="${4:-}" CGO_ENABLED=1 CC="$TC/$3" \
    go build -trimpath -ldflags "-s -w -X main.Version=$TAG" -o "$OUT/$1/libcloudflared.so" ./cmd/cloudflared
  ls -la "$OUT/$1"
}
build arm64-v8a arm64 aarch64-linux-android21-clang
build armeabi-v7a arm armv7a-linux-androideabi21-clang 7
build x86_64 amd64 x86_64-linux-android21-clang
