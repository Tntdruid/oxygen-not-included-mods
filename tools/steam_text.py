"""Writes the Steam texts of a mod from its CHANGELOG.md.

python tools/steam_text.py MultiPipe [--since 0.2.0]

steam/changenotes.bbcode   every version after the one on Steam, for the Change Notes of the Workshop page
steam/description.bbcode   the section "What's new", with the last versions

The version on Steam is read from the subscribed copy of the mod, unless --since says otherwise. Without
either, the change notes only hold the newest version. "Next (unreleased)" is left out.
"""
import argparse, re
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
STEAM_MODS = Path(r'C:\Games\ONI-mods\Steam')
HEADING = "[h2]What's new[/h2]"
SHOWN = 2      # versions in the description
LIMIT = 8000   # characters, set by Steam


def number(version):
    return tuple(int(n) for n in version.split('.'))


def bbcode(text):
    text = re.sub(r'\[([^\]]+)\]\((https?://[^)]+)\)', r'[url=\2]\1[/url]', text)
    text = re.sub(r'\*\*(.+?)\*\*', r'[b]\1[/b]', text)
    return text.replace('`', '')


def versions(changelog):
    """[(version, [changes])], the newest first."""
    found = []
    for part in re.split(r'^## ', changelog, flags=re.M)[1:]:
        title, _, body = part.partition('\n')
        match = re.match(r'(\d+(?:\.\d+)+)', title)
        if not match:
            continue
        # A change can go on over several lines.
        changes = [' '.join(c.split()) for c in re.split(r'^- ', body, flags=re.M)[1:]]
        found.append((match.group(1), [bbcode(c) for c in changes]))
    return found


def listing(found, heading):
    return '\n\n'.join(heading.format(v) + '\n[list]\n' + ''.join(f'[*]{c}\n' for c in changes) + '[/list]'
                       for v, changes in found)


def change_notes(found, since):
    new = [v for v in found if number(v[0]) > number(since)] if since else found[:1]
    return listing(new, '[b]Version {}[/b]') + '\n' if new else ''


def describe(text, found):
    """Replaces the section, or puts a new one before the last section."""
    section = HEADING + '\n' + listing(found[:SHOWN], '[b]{}[/b]') + '\n\n'
    start = text.find(HEADING)
    if start >= 0:
        end = text.find('[h2]', start + len(HEADING))
        if end < 0:
            raise SystemExit(f'{HEADING} must not be the last section')
    else:
        start = end = text.rfind('[h2]')
        if start < 0:
            raise SystemExit('The description has no [h2]')
    return text[:start] + section + text[end:]


def on_steam(mod):
    page = re.search(r'filedetails/\?id=(\d+)', (ROOT / mod / 'README.md').read_text('utf-8'))
    info = STEAM_MODS / page.group(1) / 'mod_info.yaml' if page else None
    if not info or not info.exists():
        return None
    return re.search(r'^version:\s*"?([\d.]+)', info.read_text('utf-8'), re.M).group(1)


def main():
    args = argparse.ArgumentParser()
    args.add_argument('mod')
    args.add_argument('--since')
    args = args.parse_args()
    folder = ROOT / args.mod
    found = versions((folder / 'CHANGELOG.md').read_text('utf-8'))
    since = args.since or on_steam(args.mod)
    notes = change_notes(found, since)
    description = folder / 'steam' / 'description.bbcode'
    text = describe(description.read_text('utf-8'), found)
    if len(text) > LIMIT:
        raise SystemExit(f'The description is {len(text)} characters, Steam allows {LIMIT}')
    description.write_text(text, 'utf-8', newline='\n')
    if notes:
        (folder / 'steam' / 'changenotes.bbcode').write_text(notes, 'utf-8', newline='\n')
    print(f'{args.mod}: on Steam {since or "unknown"}, newest {found[0][0]}, description {len(text)} characters,',
          'change notes written' if notes else 'nothing new for the change notes')


if __name__ == '__main__':
    main()
