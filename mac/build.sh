#!/bin/bash
# Run with bash mac/build.sh on a Mac with the Xcode command line tools.
set -euo pipefail

if [[ "$(uname -s)" != Darwin ]]; then
    echo "PixelDay for Mac must be built on macOS." >&2
    exit 1
fi

source_dir="$(cd "$(dirname "$0")" && pwd -P)"
dist="$source_dir/dist"
[[ ! -L "$dist" ]] || { echo "Refusing to build into a symlink." >&2; exit 1; }
mkdir -p "$dist"
tmp="$(mktemp -d "$dist/.build.XXXXXXXX")"
mountpoint="$tmp/mounted"
mounted=false
cleanup() {
    if $mounted; then
        hdiutil detach "$mountpoint" || return 1
    fi
    if [[ "$tmp" == "$dist"/.build.???????? ]]; then
        rm -rf "$tmp"
    fi
}
trap cleanup EXIT

payload="$tmp/payload"
app="$payload/PixelDay.app"
binary="$app/Contents/MacOS/PixelDay"
resources="$app/Contents/Resources"
icons="$tmp/PixelDay.iconset"
image="$tmp/PixelDay-Mac.dmg"
mkdir -p "$app/Contents/MacOS" "$resources" "$icons" "$mountpoint"

plutil -lint "$source_dir/Info.plist"
cp "$source_dir/Info.plist" "$app/Contents/Info.plist"
ditto "$source_dir/ui" "$resources/ui"
for size in 16 32 128 256 512; do
    sips -z "$size" "$size" "$source_dir/icon.png" \
        --out "$icons/icon_${size}x${size}.png" >/dev/null
    sips -z "$((size * 2))" "$((size * 2))" "$source_dir/icon.png" \
        --out "$icons/icon_${size}x${size}@2x.png" >/dev/null
done
iconutil -c icns "$icons" -o "$resources/PixelDay.icns"

sdk="$(xcrun --sdk macosx --show-sdk-path)"
for cpu in arm64 x86_64; do
    min_os="$(plutil -extract "LSMinimumSystemVersionByArchitecture.$cpu" raw "$app/Contents/Info.plist")"
    xcrun --sdk macosx swiftc -swift-version 5 -O -module-name PixelDay \
        -sdk "$sdk" -target "${cpu}-apple-macos${min_os}" \
        -Xlinker -rpath -Xlinker /usr/lib/swift \
        -Xlinker -rpath -Xlinker @executable_path/../Frameworks \
        -framework AppKit -framework WebKit -framework ServiceManagement \
        "$source_dir/App.swift" -o "$tmp/PixelDay-$cpu"
    xcrun vtool -show-build "$tmp/PixelDay-$cpu"
    otool -L "$tmp/PixelDay-$cpu"
done
xcrun lipo -create "$tmp/PixelDay-arm64" "$tmp/PixelDay-x86_64" -output "$binary"
chmod 755 "$binary"
# Older OS releases may need Swift compatibility libraries. Copy just the ones
# linked by this executable, as the Xcode embed Swift libraries phase would.
frameworks="$app/Contents/Frameworks"
mkdir -p "$frameworks"
xcrun swift-stdlib-tool --copy --platform macosx --scan-executable "$binary" \
    --destination "$frameworks" --filter-for-swift-os --sign -
for lib in "$frameworks"/*.dylib; do
    [[ -f "$lib" ]] || continue
    codesign --verify --strict --all-architectures "$lib"
done
# Local ad-hoc signature. This is not a Developer ID signing or notarization step.
codesign --force --sign - --timestamp=none "$app"

verify_app() {
    local bundle="$1"
    local exe="$bundle/Contents/MacOS/PixelDay"
    test -x "$exe"
    test -s "$bundle/Contents/Resources/ui/index.html"
    test -s "$bundle/Contents/Resources/PixelDay.icns"
    xcrun lipo "$exe" -verify_arch arm64 x86_64
    codesign --verify --strict --all-architectures --verbose=2 "$bundle"
}
verify_app "$app"
ln -s /Applications "$payload/Applications"
cat > "$payload/Установка.txt" <<'GUIDE'
PixelDay для Mac
Mac с Intel от macOS 10.15 • Apple Silicon от macOS 11

1. Перетащите PixelDay в папку «Программы» (Applications) в этом окне.
2. Дождитесь окончания копирования и извлеките диск PixelDay в Finder.
3. Откройте PixelDay из папки «Программы».

Виджет работает поверх других окон. Управлять им можно через значок
в строке меню. Для настройки автозапуска откройте меню виджета.

Эта сборка подписана локально без сертификата Developer ID и не прошла
нотариальную проверку Apple. При первом запуске macOS может показать
предупреждение или заблокировать приложение.
Если Finder не открывает программу, обратите внимание на сообщение
о PixelDay в разделе «Конфиденциальность и безопасность» настроек Mac.
Подробнее на сайте Apple https://support.apple.com/ru-ru/102445
GUIDE

hdiutil create -volname PixelDay -srcfolder "$payload" -fs HFS+ \
    -format UDZO -imagekey zlib-level=9 "$image"
hdiutil verify "$image"
hdiutil attach -nobrowse -readonly -mountpoint "$mountpoint" "$image"
mounted=true
verify_app "$mountpoint/PixelDay.app"
cmp "$binary" "$mountpoint/PixelDay.app/Contents/MacOS/PixelDay"
test "$(readlink "$mountpoint/Applications")" = /Applications
test -s "$mountpoint/Установка.txt"
hdiutil detach "$mountpoint"
mounted=false

# Only replace the previous generated bundle after the new disk passes validation.
if [[ -e "$dist/PixelDay.app" || -L "$dist/PixelDay.app" ]]; then
    [[ ! -L "$dist/PixelDay.app" ]]
    previous_id="$(plutil -extract CFBundleIdentifier raw "$dist/PixelDay.app/Contents/Info.plist")"
    [[ "$previous_id" == io.github.kiraherz.PixelDay ]]
    mv "$dist/PixelDay.app" "$tmp/previous.app"
fi
mv "$app" "$dist/PixelDay.app"
mv -f "$image" "$dist/PixelDay-Mac.dmg"
shasum -a 256 "$dist/PixelDay-Mac.dmg"
if [[ "${GITHUB_ACTIONS:-}" == true ]]; then
    bash "$source_dir/tests/check-finder.sh" "$dist/PixelDay-Mac.dmg"
fi
