import json
import urllib.request

# Check more repos
repos = [
    '5e-bits/5e-database',
    'aidedd/dnd5e-data',
    'Therootcompany/5e-srd-json',
    'carloseow/dnd5e-srd',
    'kyrion/dnd5e-srd',
    'nicowilliams/dnd5e-srd',
    'Skerper/dnd5e-data',
    'dnd5e-api/dnd5e-api',
    'ChaseLT/dnd5e-data',
    'DnD-5e-SRD/DnD-5e-SRD',
    'bryangruneberg/dnd5e-srd',
]

for repo in repos:
    try:
        url = f'https://api.github.com/repos/{repo}'
        req = urllib.request.Request(url, headers={'User-Agent': 'Mozilla/5.0'})
        with urllib.request.urlopen(req, timeout=10) as response:
            data = json.load(response)
            desc = data.get('description', 'No description')
            stars = data.get('stargazers_count')
            license_info = data.get('license')
            license_spdx = license_info.get('spdx_id', 'Unknown') if license_info else 'None'
            print(f'{repo}: {desc}')
            print(f'  Stars: {stars}, License: {license_spdx}')
    except Exception as e:
        print(f'{repo}: Error - {e}')
