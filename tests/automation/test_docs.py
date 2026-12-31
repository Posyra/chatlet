"""Match the bilingual guides, installed media, package contract and release fixtures."""
from pathlib import Path
import json
import re
import struct
import unittest
import xml.etree.ElementTree as ET

from build.ci import HOST_VERSION
from build.package import MOD_ID, REPO

ROOT = Path(__file__).resolve().parents[2]
GALLERY = ('bubble', 'capsule', 'full', 'home', 'selection', 'vision')
LANGUAGES = ('', '.zh-Hans')


def png_size(path):
    with path.open('rb') as stream:
        data = stream.read(24)
    if not data.startswith(b'\x89PNG\r\n\x1a\n\x00\x00\x00\rIHDR'):
        raise ValueError(f'Not a PNG: {path}')
    return struct.unpack('>II', data[16:24])


class DocumentationTests(unittest.TestCase):
    def test_production_and_proof_target_the_same_host_and_chat_api(self):
        for path in ('Chatlet.csproj', 'tests/Chatlet.Proof/Chatlet.Proof.csproj'):
            with self.subTest(path=path):
                project = ET.parse(ROOT / path)
                self.assertEqual(project.findtext('.//EverywhereHostVersion'), f'[{HOST_VERSION},2.0.0)')
                api, = project.findall('.//EverywhereModDependency[@Include="everywhere.api"]')
                self.assertEqual(api.get('Version'), '[1.2.0,2.0.0-0)')
                self.assertNotEqual(api.get('Optional', 'false').lower(), 'true')

    def test_api_rollout(self):
        for folder in (ROOT, ROOT / 'docs/mod'):
            for suffix in ('', '.zh-Hans'):
                guide = (folder / f'README{suffix}.md').read_text(encoding='utf-8')
                for term in ('1.0.0-canary.20261231.46', '`everywhere.api` 1.2', 'Canary 42', 'Canary 44',
                             '1.3.0', '1.6.0', '1.8.0', '1.4.0', '草稿' if suffix else 'draft'):
                    self.assertIn(term, guide)

    def test_references(self):
        for path in [*ROOT.glob('README*.md'), *(ROOT / 'docs').rglob('*.md')]:
            guide = path.read_text(encoding='utf-8')
            for link in re.findall(r'\]\(([^)]+)\)', guide) + re.findall(r'src(?:set)?="(.*?)"', guide):
                if link.startswith(('https://', '#')):
                    continue
                with self.subTest(path=path.name, link=link):
                    target = (path.parent / link.split('#')[0]).resolve()
                    self.assertTrue(target.is_relative_to(ROOT) and target.is_file())

    def test_manifest_and_examples(self):
        project = ET.parse(ROOT / 'Chatlet.csproj')
        baseline = '1.0.0-canary.20261231.46'
        self.assertEqual(project.findtext('.//EverywhereHostVersion'), f'[{baseline},2.0.0)')
        self.assertEqual(project.findtext('.//EverywhereModId'), MOD_ID)
        self.assertEqual(project.findtext('.//RepositoryUrl'), 'https://github.com/' + REPO)
        wanted = {'intro.png', 'intro-dark.png'}
        for lang in LANGUAGES:
            guide = (ROOT / f'README{lang}.md').read_text(encoding='utf-8')
            self.assertIn('>=' + baseline, guide)
            for word in (MOD_ID, 'Ctrl+Shift+B', '⌘⇧B', 'Ctrl+Shift+M', '⌘⇧M', 'Shift+F10',
                         'intro-dark.png', 'releases/latest', '<2.0.0', 'Posyra/context-insight', 'Posyra/framelet'):
                self.assertIn(word, guide)
            self.assertNotIn('Every' + 'Where', guide)
            for new in ('Ctrl/⌘+K', 'Ctrl/⌘+O', '1.4+', '1.5+', '85', '428', '496', '275'):
                self.assertIn(new, guide)
            self.assertNotIn('点减号', guide)
            self.assertNotIn('Click minus', guide)
            bundled = (ROOT / 'docs/mod' / f'README{lang}.md').read_text(encoding='utf-8')
            self.assertIn('遥测' if lang else 'telemetry', bundled)
            self.assertIn('1.4', bundled)
            self.assertIn('1.5', bundled)
            for doc in (guide, bundled):
                for label in ('everywhere.api', 'Ctrl/⌘+H', 'Ctrl+Shift+V', '⌘⇧V',
                              '在气泡中显示聊天扩展' if lang else 'Show chat extensions in the bubble'):
                    self.assertIn(label, doc)
            menu = f'docs/examples/framelet-actions{lang}.png'
            self.assertIn(menu, guide)
            self.assertGreaterEqual(min(png_size(ROOT / menu)), 480)
            self.assertGreater(len((ROOT / 'docs/mod' / f'README{lang}.md').read_text(encoding='utf-8')), 750)
            for name in GALLERY + ('quick', 'responding', 'activity', 'question', 'quick-actions', 'options', 'insights'):
                image = f'{name}{lang}.png'
                if name in GALLERY:
                    wanted.add(image)
                directory = 'images' if name in GALLERY else 'examples'
                file = f'docs/{directory}/{image}'
                with self.subTest(file=file):
                    self.assertIn(file, guide)
                    width, height = png_size(ROOT / file)
                    self.assertGreaterEqual(width, 900)
                    self.assertGreaterEqual(height, 350)
            clip = f'docs/examples/walkthrough{lang}.mp4'
            self.assertIn(clip, guide)
            blob = (ROOT / clip).read_bytes()
            self.assertEqual(blob[4:8], b'ftyp')
            self.assertIn(b'avc1', blob)
            self.assertLess(blob.index(b'moov'), blob.index(b'mdat'))
            self.assertLess(len(blob), 20*1024*1024)
        gallery = ROOT / 'docs/images'
        self.assertEqual(wanted, {p.name for p in gallery.glob('*.png')})
        self.assertEqual(png_size(gallery / 'intro.png'), png_size(gallery / 'intro-dark.png'))
        for name in GALLERY:
            self.assertEqual(*[png_size(gallery / f'{name}{lang}.png') for lang in LANGUAGES])

    def test_runtime_and_fixture_boundaries(self):
        project = ET.parse(ROOT / 'Chatlet.csproj')
        deps = {dep.attrib['Include']: dep.attrib for dep in project.findall('.//EverywhereModDependency')}
        pins = json.loads((ROOT / 'tests/fixtures/companions.json').read_text(encoding='utf-8'))
        deps.pop('everywhere.api')
        self.assertEqual({p['id'] for p in pins}, deps.keys())
        for pin in pins:
            self.assertEqual(deps[pin['id']]['Optional'], 'true')
            self.assertRegex(pin['sha256'], '^[0-9a-f]{64}$')
            low, high = deps[pin['id']]['Version'][1:-1].split(',')
            parts = lambda value: tuple(map(int, value.split('.')))
            self.assertTrue(parts(low) <= parts(pin['version']) < parts(high))
        self.assertTrue(all('examples' not in e.attrib['Include'] and 'fixtures' not in e.attrib['Include']
                            for e in project.findall('.//Content')))

    def test_localized_settings(self):
        keys = []
        for lang in LANGUAGES:
            data = ET.parse(ROOT / f'I18N/Strings{lang}.resx').findall('./data')
            self.assertTrue(all(e.findtext('value', '').strip() for e in data))
            names = {e.attrib['name'] for e in data}
            self.assertEqual(len(data), len(names))
            keys.append(names)
        self.assertEqual(*keys)
        settings = (ROOT / 'Services/ChatletSettings.cs').read_text(encoding='utf-8')
        self.assertTrue(set(re.findall(r'LocaleKey\.(Chatlet_\w+)', settings)) <= keys[0])
        self.assertEqual(len(re.findall(r'\[Settings(?:Integer|String)?Item\(', settings)), 85)
        self.assertEqual(len({key for key in keys[0] if key.startswith('Chatlet_Group_')}), 7)
