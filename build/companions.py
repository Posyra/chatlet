"""Fetch known release packages for isolated integration tests. Never install them in the real profile."""
from __future__ import annotations

import json
from pathlib import Path
import re
import subprocess
from tempfile import TemporaryDirectory

from .package import sha256


def prepare() -> None:
    pins = json.loads(Path('tests/fixtures/companions.json').read_bytes())
    expected = {'posyra.context-insight': 'context-insight', 'posyra.framelet': 'framelet'}
    if len(pins) != 2 or {entry['id'] for entry in pins} != expected.keys():
        raise ValueError('Expected both optional companions')
    output = Path('artifacts/downloads')
    output.mkdir(parents=True, exist_ok=True)
    for pin in pins:
        name, version, digest = pin['id'], pin['version'], pin['sha256']
        if not re.fullmatch(r'\d+\.\d+\.\d+', version) or not re.fullmatch('[0-9a-f]{64}', digest):
            raise ValueError('Invalid companion release pin')
        target = output / f'{name}-{version}.zip'
        if target.exists() and sha256(target) == digest:
            continue
        url = f'https://github.com/Posyra/{expected[name]}/releases/download/v{version}/{target.name}'
        with TemporaryDirectory(dir=output) as tmp:
            archive = Path(tmp) / target.name
            subprocess.run(['curl', '--proto', '=https', '--proto-redir', '=https', '--fail', '--location',
                            '--silent', '--show-error', '--retry', '3', '--retry-all-errors', '--connect-timeout', '15',
                            '--max-time', '180', '--max-filesize', '67108864', '--output', str(archive), url], check=True)
            if sha256(archive) != digest:
                raise ValueError(f'Unexpected checksum for {target.name}')
            archive.replace(target)


if __name__ == '__main__':
    prepare()
