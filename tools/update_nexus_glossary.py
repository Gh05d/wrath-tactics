#!/usr/bin/env python3
"""Replace the glossary section of the Nexus mod page with the README's glossary.

    python3 tools/update_nexus_glossary.py --out DIR           # dry run, writes nothing to Nexus
    python3 tools/update_nexus_glossary.py --out DIR --apply   # needs NEXUSMODS_API_KEY

Everything before the glossary heading and from "Requirements" on is kept. Both markers
must exist exactly once, otherwise nothing is sent. DIR receives the page text before the
change (before.bbcode, before.raw.txt) and the new one (after.bbcode).

API: GET /v3/games/{domain}/mods/{id} (public) and PATCH /v3/mods/{id} (experimental).
"""
import argparse
import html
import json
import os
import re
import sys
import time
import urllib.error
import urllib.request

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gen_nexus_glossary import render  # noqa: E402

API = 'https://api.nexusmods.com/v3'
GAME, MOD = 'pathfinderwrathoftherighteous', '1005'
START = '[b][size=5]Glossary[/size][/b]'
END = '[b]Requirements[/b]'


def decode(raw):
    """Stored text (HTML entities, <br /> line breaks) -> the BBCode the page editor shows."""
    text = raw.replace('\r\n', '\n')
    text = re.sub(r'\n?<br\s*/?>', '\n', text)
    return html.unescape(text)


def splice(page, glossary):
    for marker in (START, END):
        if page.count(marker) != 1:
            raise ValueError(f'marker {marker!r} found {page.count(marker)} times, expected 1')
    if not glossary.startswith(START) or END in glossary:
        raise ValueError('rendered glossary has unexpected markers')
    start, end = page.index(START), page.index(END)
    if end < start:
        raise ValueError('markers are in the wrong order')
    return page[:start] + glossary.strip() + '\n\n' + page[end:]


def request(method, path, key=None, body=None):
    headers = {'Accept': 'application/json', 'User-Agent': 'nexus-description-updater/1.0'}
    data = None
    if key:
        headers['apikey'] = key
    if body is not None:
        headers['Content-Type'] = 'application/json'
        data = json.dumps(body).encode('utf-8')
    req = urllib.request.Request(API + path, data=data, headers=headers, method=method)
    try:
        with urllib.request.urlopen(req, timeout=60) as res:
            payload = res.read()
            return json.loads(payload) if payload else None
    except urllib.error.HTTPError as err:
        detail = err.read().decode('utf-8', 'replace')[:1000]
        raise SystemExit(f'{method} {path}: HTTP {err.code} {detail}')


def fetch():
    return request('GET', f'/games/{GAME}/mods/{MOD}')['data']


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--readme', default='README.md')
    parser.add_argument('--out', required=True)
    parser.add_argument('--apply', action='store_true')
    args = parser.parse_args()

    with open(args.readme, encoding='utf-8') as f:
        glossary = render(f.read())
    mod = fetch()
    before = decode(mod['description'])
    after = splice(before, glossary)

    os.makedirs(args.out, exist_ok=True)
    for name, text in (('before.raw.txt', mod['description']), ('before.bbcode', before), ('after.bbcode', after)):
        with open(os.path.join(args.out, name), 'w', encoding='utf-8', newline='') as f:
            f.write(text)
    print(f'{mod["name"]}: page {len(before)} -> {len(after)} characters')

    if after == before:
        print('glossary is already up to date')
        return
    if not args.apply:
        print('dry run, nothing sent')
        return
    key = os.environ.get('NEXUSMODS_API_KEY')
    if not key:
        raise SystemExit('NEXUSMODS_API_KEY is not set')
    request('PATCH', f'/mods/{mod["id"]}', key, {'description': after})

    # The public GET may lag behind the write for a moment.
    for _ in range(6):
        if decode(fetch()['description']).strip() == after.strip():
            print('updated and verified')
            return
        time.sleep(10)
    raise SystemExit('update was accepted, but the page text differs from what was sent')


if __name__ == '__main__':
    main()
