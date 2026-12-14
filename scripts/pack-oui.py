# Packs the IEEE list (https://standards-oui.ieee.org/oui/oui.csv) into data/oui.tsv.gz.
# Usage: python -I scripts/pack-oui.py <oui.csv> data/oui.tsv.gz
import csv, gzip, io, sys, re
rows = {}
with open(sys.argv[1], encoding='utf-8-sig', newline='') as f:
    for r in csv.DictReader(f):
        prefix = r['Assignment'].strip().upper()
        name = ' '.join(r['Organization Name'].split()).replace('\t', ' ')
        if re.fullmatch(r'[0-9A-F]{6}', prefix) and name and name != 'IEEE Registration Authority' and name != 'Private':
            rows.setdefault(prefix, name)
data = ''.join(f'{p}\t{rows[p]}\n' for p in sorted(rows)).encode('utf-8')
with open(sys.argv[2], 'wb') as out:
    with gzip.GzipFile(fileobj=out, mode='wb', mtime=0) as z:
        z.write(data)
print(len(rows), 'prefixes')
