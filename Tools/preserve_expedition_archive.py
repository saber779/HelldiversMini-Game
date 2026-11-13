"""Preserve only the expedition PlayerPrefs entries around editor regressions."""
from pathlib import Path
import argparse
import base64
import json
import winreg

PREFIX = 'MiniHelldivers.Expedition.Archive.v1'
PATHS = [r'Software\Unity\UnityEditor\Local\Mini Helldivers', r'Software\Local\Mini Helldivers']


def snapshot():
    entries = []
    for path in PATHS:
        try:
            key = winreg.OpenKey(winreg.HKEY_CURRENT_USER, path)
        except FileNotFoundError:
            continue
        with key:
            for index in range(winreg.QueryInfoKey(key)[1]):
                name, value, kind = winreg.EnumValue(key, index)
                if name.startswith(PREFIX):
                    binary = isinstance(value, bytes)
                    entries.append(dict(path=path, name=name, kind=kind, binary=binary,
                                        value=base64.b64encode(value).decode('ascii') if binary else value))
    return entries


def restore(entries):
    expected = {(entry['path'], entry['name']) for entry in entries}
    for existing in snapshot():
        if (existing['path'], existing['name']) not in expected:
            with winreg.OpenKey(winreg.HKEY_CURRENT_USER, existing['path'], 0, winreg.KEY_SET_VALUE) as key:
                winreg.DeleteValue(key, existing['name'])
    for entry in entries:
        with winreg.CreateKey(winreg.HKEY_CURRENT_USER, entry['path']) as key:
            value = base64.b64decode(entry['value']) if entry['binary'] else entry['value']
            winreg.SetValueEx(key, entry['name'], 0, entry['kind'], value)
    assert snapshot() == entries, 'Archive preferences did not restore exactly'


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('action', choices=['snapshot', 'restore'])
    args = parser.parse_args()
    path = Path(__file__).resolve().parents[1] / 'Art/Expedition/ArchiveBeforeRegression.json'
    if args.action == 'snapshot':
        if path.exists():
            raise SystemExit('Snapshot already exists; preserve it until restoration')
        path.write_text(json.dumps(snapshot(), ensure_ascii=False, indent=2), encoding='utf8')
        print('EXPEDITION_ARCHIVE_SNAPSHOT_SAVED')
    else:
        restore(json.loads(path.read_text(encoding='utf8')))
        print('EXPEDITION_ARCHIVE_RESTORED')
