import json
import urllib.request

# Search GitHub for SRD 5.2.1 JSON datasets
repos = [
    '5e-bits/5e-database',
    'TheGiddyLimit/homebrew',
    'kappatau/5e-database',
    'jimsdennis/srd-data',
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
