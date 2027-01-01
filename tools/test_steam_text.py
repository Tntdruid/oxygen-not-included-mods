"""python tools/test_steam_text.py"""
import unittest
from steam_text import change_notes, describe, versions

LOG = '''# Changelog

## Next (unreleased)

- Not out yet.

## 0.10.0 (2027-01-02)

- **Bold** and `code`, with a [link](https://example.com/a).
- A change that goes on
  over two lines.

## 0.9.0 (2027-01-01)

- Nine.

## 0.2.0 (2026-12-31)

- Two.

## 0.1.0 (2026-12-30)

- One.
'''
PAGE = '[h1]Mod[/h1]\n\n[h2]How[/h2]\ntext\n\n[h2]Good to know[/h2]\nlast\n'


class SteamText(unittest.TestCase):
    def setUp(self):
        self.found = versions(LOG)

    def test_versions(self):
        self.assertEqual([v for v, _ in self.found], ['0.10.0', '0.9.0', '0.2.0', '0.1.0'])
        self.assertEqual(self.found[0][1], ['[b]Bold[/b] and code, with a [url=https://example.com/a]link[/url].',
                                            'A change that goes on over two lines.'])

    def test_notes_hold_all_versions_since_steam(self):
        notes = change_notes(self.found, '0.2.0')
        self.assertIn('Version 0.10.0', notes)
        self.assertIn('Version 0.9.0', notes)
        self.assertNotIn('Version 0.2.0', notes)
        self.assertNotIn('Not out yet', notes)

    def test_notes_without_a_known_version(self):
        self.assertEqual(change_notes(self.found, None).count('Version'), 1)
        self.assertEqual(change_notes(self.found, '0.10.0'), '')

    def test_description(self):
        text = describe(PAGE, self.found)
        self.assertLess(text.index('[h2]How'), text.index("[h2]What's new"))
        self.assertLess(text.index("[h2]What's new"), text.index('[h2]Good'))
        self.assertTrue(text.endswith('last\n'))
        self.assertNotIn('One.', text)
        self.assertEqual(describe(text, self.found), text)


unittest.main()
