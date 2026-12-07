#!/bin/bash
# Самопроверка в эмуляторе: ставим отладочную сборку, запускаем с ci_test,
# снимаем экран на каждом шаге и проверяем туннель «доступ из дома» и распознавание.
set -x
APK="$1"
mkdir -p shots
adb install -r -g "$APK" || exit 1
adb logcat -c
adb shell am start -n uz.maktabtuch.app/.MainActivity --ez ci_test true
timeout 420 adb logcat -v brief -s MKTCI:I AndroidRuntime:E | while IFS= read -r line; do
  line="${line%$'\r'}"
  echo "$line"
  case "$line" in
    *"shot "*) name="${line##*shot }"; adb exec-out screencap -p > "shots/$name.png" ;;
    *"tunnel url="*) echo "${line##*url=}" > shots/tunnel-url.txt ;;
    *"tunnel error"*) echo "$line" > shots/tunnel-error.txt ;;
    *"rec ok"*|*"rec error"*) echo "$line" > shots/rec.txt ;;
    *"FATAL EXCEPTION"*) echo "$line" >> shots/crash.txt ;;
  esac
  if [ -f shots/done.png ] && [ -f shots/rec.txt ] && { [ -f shots/tunnel-url.txt ] || [ -f shots/tunnel-error.txt ]; }; then break; fi
done
if [ -f shots/tunnel-url.txt ]; then
  url="$(cat shots/tunnel-url.txt)"
  for i in 1 2 3 4 5 6; do
    curl -s -m 20 "$url" > shots/tunnel-response.txt && grep -q maktabtuch-ci-ok shots/tunnel-response.txt && break
    sleep 5
  done
fi
adb logcat -d > shots/logcat.txt
ls -la shots
cat shots/rec.txt shots/tunnel-url.txt shots/tunnel-error.txt shots/tunnel-response.txt shots/crash.txt 2>/dev/null
exit 0
