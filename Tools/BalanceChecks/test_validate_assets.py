"""Negative regression: required item-effect components cannot be silently skipped.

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

    with TemporaryDirectory(prefix='necrocis-missing-item-effects-') as output:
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
        expected = relative + ' required PlayerItemCombatEffects component is present'
        if removals != [1] or exit_code != 1 or expected not in report['failures']:
            raise AssertionError(f'{relative}: missing component was not reported: {report}')
        print('PASS: missing PlayerItemCombatEffects is a failure in ' + relative)
