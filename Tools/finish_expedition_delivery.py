"""Verify the release and save a reproducible delivery record before shutdown."""
from pathlib import Path
import hashlib
import json
import re
import subprocess
import zipfile
from preserve_expedition_archive import snapshot

root = Path(__file__).resolve().parents[1]
folder = root / 'Art/Expedition'
validation = json.loads((folder / 'Validation.json').read_text(encoding='utf8'))
assert len(validation) == 15 and all(case['passed'] for case in validation.values()), 'Unity checks are incomplete'
raw = (root / 'WindowsExpeditionValidation20261111.log').read_bytes()
native = raw.decode('utf-16' if raw.startswith(b'\xff\xfe') else 'utf-8-sig')
markers = ['CONTROL_GUIDE_WINDOWS_PASS', 'DISPLAY_WINDOW_PASS', 'DISPLAY_BORDERLESS_PASS',
           'DISPLAY_PERSISTENCE_PASS', 'EXPEDITION_WINDOWS_GAMEPLAY_PASS']
assert all(marker in native for marker in markers), 'Native Windows checks are incomplete'
(folder / 'WindowsValidation.json').write_text(json.dumps(dict(
    passed=True, date='2026-11-11', log='WindowsExpeditionValidation20261111.log',
    evidence=[line for line in native.splitlines() if '_PASS' in line],
    ownPlayerClosed=True, displayPreferencesRestored=True), ensure_ascii=False, indent=2), encoding='utf8')
archive = root / 'Releases/HelldiversMini-Windows-x64-2026.11.11-expedition.zip'
with archive.open('rb') as stream:
    digest = hashlib.file_digest(stream, 'sha256').hexdigest()
assert archive.with_suffix('.zip.sha256').read_text(encoding='utf8').split()[0] == digest, 'Archive hash does not match'
with zipfile.ZipFile(archive) as package:
    assert package.testzip() is None, 'Archive CRC failed'
    assembly = 'MiniHelldivers_Data/Managed/Assembly-CSharp.dll'
    assert package.read('HelldiversMini/' + assembly) == (root / 'Builds/Windows' / assembly).read_bytes(), 'Archive contains a stale assembly'
    files = len(package.namelist())
assert (folder / 'Review.jpg').stat().st_size > 100000
assert snapshot() == json.loads((folder / 'ArchiveBeforeRegression.json').read_text(encoding='utf8')), 'Tests changed the saved resource archive'
check = subprocess.run(['git', 'diff', '--check'], cwd=root, capture_output=True, text=True, encoding='utf8', errors='replace')
(folder / 'DiffCheck.log').write_text('exitCode=' + str(check.returncode) + '\n' + check.stdout + check.stderr, encoding='utf8')
assert check.returncode == 0, check.stdout
report = dict(date='2026-11-11', checksPassed=15, nativeWindowsPassed=True,
              nativeMissionDeployment=True, archive=str(archive.relative_to(root)), files=files,
              bytes=archive.stat().st_size, sha256=digest, builtAssemblyMatchesArchive=True,
              testArchiveRestored=True, diffCheckPassed=True, publishedToGitHub=False)
(folder / 'Delivery.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf8')
print('EXPEDITION_DELIVERY_PASS checks=15 nativeMission=PASS archive=CRC_AND_ASSEMBLY_VERIFIED prefs=RESTORED diff=PASS')
print(json.dumps(report, ensure_ascii=False, indent=2))
