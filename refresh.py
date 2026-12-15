#!/usr/bin/env python3
"""Maintain the independent Posyra source from the projects' attested public ZIPs."""
from __future__ import annotations

import argparse
from datetime import datetime
import hashlib
import json
from pathlib import Path
import re
import shutil
import subprocess
from tempfile import TemporaryDirectory
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parent
PROJECTS = {'chatlet': 'utilities', 'framelet': 'utilities', 'context-insight': 'tools'}
WORKFLOW = '.github/workflows/release.yml'
PINS = ROOT / 'releases.json'
PUBLIC_KEY = ROOT / 'signing.pub'


def require(test, message):
    if not test:
        raise ValueError(message)


def version(raw):
    require(re.fullmatch(r'(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)', raw), 'Expected X.Y.Z')
    return tuple(int(s) for s in raw.split('.'))


def release(repo, tag=None):
    fields = 'tagName,publishedAt,assets,isPrerelease,isDraft,targetCommitish'
    args = ['gh', 'release', 'view', '--repo', repo, '--json', fields]
    record = json.loads(subprocess.check_output(args + ([tag] if tag else [])))
    require(not record['isPrerelease'] and not record['isDraft'] and record['publishedAt'], 'Not a stable release')
    require(record['tagName'].startswith('v'), 'Expected a versioned tag')
    version(record['tagName'][1:])
    return record


def download(path, url, assets):
    asset, = [a for a in assets if a['name'] == path.name]
    require(asset['url'] == url and asset['state'] == 'uploaded', 'Unexpected asset')
    subprocess.run(['curl', '--proto', '=https', '--proto-redir', '=https', '--fail', '--silent', '--show-error',
                    '--location', '--retry', '3', '--retry-all-errors', '--connect-timeout', '15', '--max-time', '180',
                    '--max-filesize', '67108864', '--output', path, url], check=True)
    digest = hashlib.sha256(path.read_bytes()).hexdigest()
    require('sha256:' + digest == asset['digest'] and path.stat().st_size == asset['size'], 'Release digest mismatch')
    return digest


def fetch(project, folder, prior, update):
    repo = 'Posyra/' + project
    mod_id = 'posyra.' + project
    if not update:
        require(prior and version(prior['version']), 'Missing version pin')
    info = release(repo, None if update else 'v' + prior['version'])
    tag = info['tagName']
    current = tag[1:]
    commit = subprocess.check_output(['gh', 'api', f'repos/{repo}/commits/{tag}', '--jq', '.sha'], text=True).strip()
    require(re.fullmatch('[a-f0-9]{40}', commit), 'Invalid release commit')
    package = folder / f'{mod_id}-{current}.zip'
    url = f'https://github.com/{repo}/releases/download/{tag}/{package.name}'
    digest = download(package, url, info['assets'])
    checksum = package.with_suffix('.zip.sha256')
    download(checksum, url + '.sha256', info['assets'])
    require(checksum.read_bytes() == f'{digest}  {package.name}\n'.encode('ascii'), 'Published checksum mismatch')
    subprocess.run(['gh', 'attestation', 'verify', package, '--repo', repo, '--signer-workflow', repo + '/' + WORKFLOW,
                    '--source-ref', 'refs/heads/main', '--source-digest', commit, '--deny-self-hosted-runners'], check=True)
    with ZipFile(package) as archive:
        manifest = json.loads(archive.read('mod.json'))
        require(manifest['id'] == mod_id and manifest['version'] == current and manifest['author'] == 'Posyra', 'Manifest mismatch')
        require(archive.getinfo(manifest['icon']).file_size <= 32768, 'Oversized icon')
        require(manifest['repository']['url'] == 'https://github.com/' + repo, 'Wrong project')
    pin = dict(version=current, commit=commit, sha256=digest, size=package.stat().st_size,
               publishedAt=int(datetime.fromisoformat(info['publishedAt'].replace('Z', '+00:00')).timestamp()), url=url)
    if prior:
        require(version(current) >= version(prior['version']), 'Version downgrade')
        if not update or current == prior['version']:
            require(prior == pin, 'Published version changed')
    print(f'{mod_id} {current} {digest}')
    return pin, package


def inspect(site, pins, packages):
    index = json.loads((site / 'index.json').read_bytes())
    require(index['id'] == 'posyra.mods' and index['format'] == 2, 'Unexpected index')
    require(index['publicKey'] == PUBLIC_KEY.read_text().strip() and index['signature'], 'Different signer or unsigned index')
    require(sorted(m['id'] for m in index['mods']) == sorted('posyra.' + p for p in PROJECTS), 'Unexpected mod set')
    for mod in index['mods']:
        project = mod['id'].split('.', 1)[1]
        pin = pins[project]
        entry, = mod['versions']
        require(mod['channels']['stable'] == entry['version'] == pin['version'], 'Wrong stable version')
        require(mod['metadata']['category'] == PROJECTS[project] and entry['publishedAt'] == pin['publishedAt'], 'Metadata mismatch')
        require(entry['artifact']['signature'] and all(entry['artifact'][k] == pin[k] for k in ['url', 'size', 'sha256']), 'Artifact mismatch')
        with ZipFile(packages[project]) as archive:
            for link, name in [(mod['icon'], 'Assets/Icon.svg'), (entry['licenseUrl'], 'LICENSE'),
                               (entry['readme']['en'], 'README.md'),
                               (entry['readme']['zh-hans'], 'README.zh-Hans.md')]:
                local = (site / link).resolve()
                require(local.is_relative_to(site.resolve()) and local.read_bytes() == archive.read(name), 'Public file mismatch')


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--update', action='store_true', help='Promote the latest stable versions and sign with the original source key')
    cli.add_argument('--key', type=Path, help='Local private signing key, kept outside the repository')
    cli.add_argument('--sdk', type=Path, help='Path to Everywhere.Modding.Sdk.dll')
    args = cli.parse_args()
    if args.update:
        require(args.sdk and args.sdk.is_file() and args.key and args.key.is_file(), 'Specify --key and --sdk')
        require(not args.key.resolve().is_relative_to(ROOT), 'Use an offline key outside the repository')
    prior = json.loads(PINS.read_bytes()) if PINS.exists() else {}
    with TemporaryDirectory(prefix='posyra-source-') as temp:
        folder = Path(temp)
        pins, packages = {}, {}
        for project in PROJECTS:
            pins[project], packages[project] = fetch(project, folder, prior.get(project), args.update)
        if not args.update or prior == pins:
            inspect(ROOT, pins, packages)
            print('All releases, attestations, public files and metadata match.')
            return
        spec = json.loads((ROOT / 'source.json').read_bytes())
        spec['packages'] = [dict(path=str(packages[p]), category=PROJECTS[p], channels=['stable'],
                                 artifactUrl=pin['url'], publishedAt=pin['publishedAt']) for p, pin in pins.items()]
        config = folder / 'spec.json'
        config.write_text(json.dumps(spec, ensure_ascii=False, indent=2), encoding='utf-8')
        site = folder / 'site'
        site.mkdir()
        subprocess.run(['dotnet', args.sdk.resolve(), 'build-index', config, site / 'index.json', args.key.resolve()], check=True)
        inspect(site, pins, packages)
        for name in ['icons', 'details']:
            shutil.copytree(site / name, ROOT / name, dirs_exist_ok=True)
        PINS.write_text(json.dumps(pins, indent=2) + '\n', encoding='utf-8')
        shutil.copyfile(site / 'index.json', ROOT / 'index.json')
        print('Review the signed changes before publishing the mod-source branch.')


if __name__ == '__main__':
    main()
