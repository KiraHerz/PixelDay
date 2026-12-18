#!/bin/bash
# Run from the repository root in an interactive macOS runner:
#   bash mac/tests/check-finder.sh mac/dist/PixelDay-Mac.dmg
# Simulates copying from the disk and launching through Launch Services.
# Does not change Gatekeeper, signing, quarantine, login items or /Applications.
set -euo pipefail

[[ "$(uname -s)" == Darwin ]] || { echo "This check needs macOS." >&2; exit 1; }
image="${1:-mac/dist/PixelDay-Mac.dmg}"
test -s "$image"
scratch="$(mktemp -d "${TMPDIR:-/tmp}/pixelfinder.XXXXXXXX")"
mountpoint="$scratch/volume"
installed="$scratch/Applications/PixelDay.app"
executable="$installed/Contents/MacOS/PixelDay"
attached=false
cleanup() {
    if $attached; then
        hdiutil detach "$mountpoint" || return 1
    fi
    if [[ "$scratch" == */pixelfinder.???????? ]]; then
        rm -rf "$scratch"
    fi
}
trap cleanup EXIT

sw_vers
echo "Runner architecture: $(uname -m)"
shasum -a 256 "$image"
hdiutil verify "$image"
mkdir -p "$mountpoint" "$scratch/Applications"
hdiutil attach -nobrowse -readonly -mountpoint "$mountpoint" "$image"
attached=true
test "$(readlink "$mountpoint/Applications")" = /Applications
ditto "$mountpoint/PixelDay.app" "$installed"
cmp "$executable" "$mountpoint/PixelDay.app/Contents/MacOS/PixelDay"
hdiutil detach "$mountpoint"
attached=false

plist="$installed/Contents/Info.plist"
plutil -lint "$plist"
[[ "$(plutil -extract CFBundleExecutable raw "$plist")" == PixelDay ]]
[[ "$(plutil -extract CFBundleIdentifier raw "$plist")" == io.github.kiraherz.PixelDay ]]
echo "Minimum macOS: $(plutil -extract LSMinimumSystemVersion raw "$plist")"
test -x "$executable"
test -s "$installed/Contents/Resources/ui/index.html"
file "$executable"
xcrun lipo "$executable" -verify_arch arm64 x86_64
codesign --verify --strict --all-architectures --verbose=2 "$installed"

# open -W waits for termination, but its own exit code alone is not proof
# that the app's WebKit view initialized. Capture the Swift success line.
python3 - "$installed" "$scratch" <<'PY'
import pathlib
import subprocess
import sys

app, tmp = map(pathlib.Path, sys.argv[1:])
out, err = tmp / "stdout.log", tmp / "stderr.log"
out.touch()
err.touch()
args = ["/usr/bin/open", "-n", "-W", "--stdout", str(out), "--stderr", str(err),
        str(app), "--args", "--smoke-test", "--test-window"]
print("Launching the copied app via Launch Services with a 65-second timeout.", flush=True)
try:
    result = subprocess.run(args, timeout=65)
except subprocess.TimeoutExpired:
    sys.exit("Launch Services did not finish in time. Check the runner's GUI session and logs.")
finally:
    stdout = out.read_text(errors="replace")
    stderr = err.read_text(errors="replace")
    if stdout:
        print("PixelDay stdout:", stdout[-4000:], flush=True)
    if stderr:
        print("PixelDay stderr:", stderr[-4000:], file=sys.stderr, flush=True)

if result.returncode:
    sys.exit(f"Launch Services returned {result.returncode}.")
if "PixelDay window and menu bar item are visible." not in stdout:
    sys.exit("Window or menu bar item not confirmed.")
if not any(line.startswith("PixelDay smoke test passed:") for line in stdout.splitlines()):
    sys.exit("No Swift success marker from the copied app.")
print("PASS: The copied PixelDay.app finished its smoke test via Launch Services.")
PY
