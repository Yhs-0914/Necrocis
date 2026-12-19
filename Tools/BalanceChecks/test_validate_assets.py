"""Negative regressions for required components and registered item IDs.

Runs the real validator with an in-memory filtered asset read. No game files are
written, and each validator report is isolated in a temporary directory.
"""
from contextlib import redirect_stdout
from io import StringIO
from pathlib import Path
from tempfile import TemporaryDirectory
from unittest.mock import patch
import json
import re
import runpy
import sys


ROOT = Path(__file__).resolve().parents[2]
VALIDATOR = Path(__file__).with_name('validate_assets.py')
ASSETS = [
    'Assets/_Project/Scenes/Hub.unity',
    'Assets/_Project/Art/Generated/FinalBoss/FinalBossPlayerFallback.prefab',
]
original_read_text = Path.read_text


def run_validator(filtered_read_text):
    with TemporaryDirectory(prefix='necrocis-asset-checks-') as output:
        with patch.object(Path, 'read_text', filtered_read_text), \
                patch.object(sys, 'argv', [str(VALIDATOR), '--output-dir', output]), \
                redirect_stdout(StringIO()):
            try:
                runpy.run_path(str(VALIDATOR), run_name='__main__')
            except SystemExit as result:
                exit_code = result.code
            else:
                exit_code = 0
        report = json.loads((Path(output) / 'asset_checks.json').read_text())
        return exit_code, report['failures']


for relative in ASSETS:
    target = ROOT / relative
    removals = []

    def filtered_read_text(path, *args, **kwargs):
        text = original_read_text(path, *args, **kwargs)
        if path.resolve() != target.resolve():
            return text
        blocks = re.split(r'(?m)(?=^--- !u!)', text)
        retained = []
        for block in blocks:
            if re.search(r'^  m_EditorClassIdentifier: .*::Necrocis\.PlayerItemCombatEffects\s*$', block, re.M):
                removals.append(1)
            else:
                retained.append(block)
        return ''.join(retained)

    exit_code, failures = run_validator(filtered_read_text)
    expected = relative + ' required PlayerItemCombatEffects component is present'
    if removals != [1] or exit_code != 1 or expected not in failures:
        raise AssertionError(f'{relative}: missing component was not reported: {failures}')
    print('PASS: missing PlayerItemCombatEffects is a failure in ' + relative)


# Each edit is applied in memory. The first two keep the total unchanged.
definitions = ROOT / 'Assets/_Project/Scripts/Gameplay/Items/ItemDefinition.cs'
for replacement, diagnostic in [
    ('"opening_cartilage"', "unexpected=['opening_cartilage']"),
    ('"distance_lens"', "duplicates=['distance_lens']"),
    ('null', 'actual=113'),
]:
    def replace_item(path, *args, **kwargs):
        text = original_read_text(path, *args, **kwargs)
        if path.resolve() == definitions:
            text = text.replace('new ItemDefinition("burst_valve"', 'new ItemDefinition(' + replacement, 1)
        return text

    exit_code, failures = run_validator(replace_item)
    if exit_code != 1 or not any("missing=['burst_valve']" in message and diagnostic in message for message in failures):
        raise AssertionError(f'Expected {diagnostic}, got {failures}')
    print('PASS: invalid item catalog rejected with ' + diagnostic)
