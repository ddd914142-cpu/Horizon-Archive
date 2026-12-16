"""Check release archive paths for common accidental private-data inclusions.

Includes a limited scan of text files. This is not a comprehensive secrets or licensing audit.
"""
import re
import sys
import zipfile
from pathlib import Path

archive = Path(sys.argv[1])
patterns = [
    r'(^|/)(?:\.ssh|\.env|\.git|logs?|profiles?|cache|background-assets)(?:/|$)',
    r'(^|/)(?:settings|state|custom-themes|backgrounds)\.json$',
    r'\.(?:pfx|p12|pem|key|log)$',
]
with zipfile.ZipFile(archive) as bundle:
    names = [entry.filename for entry in bundle.infolist() if not entry.is_dir()]
    hits = [name for name in names if any(re.search(pattern, name, re.I) for pattern in patterns)]
    if hits:
        raise SystemExit('Potential private files in archive: ' + ', '.join(hits))
    game_key_resources = [name for name in names if name.lower().endswith(('fh6keys.bin', 'legacytfit.bin'))]
    print(f'No common private-data paths found in {len(names)} files.')
    print('Game key resources requiring separate rights review:', ', '.join(game_key_resources) or 'none')
    text_extensions = ('.cs', '.csproj', '.xaml', '.html', '.js', '.css', '.json', '.md', '.txt', '.xml', '.nuspec', '.ps1', '.config', '.yml', '.yaml')
    content_patterns = {
        'developer profile path': r'(?i)C:\\\\?Users\\\\?(?:elevator9219|ELEVAT~1)\\\\?',
        'private key header': r'-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----',
        'GitHub token': r'\b(?:ghp|github_pat)_[A-Za-z0-9_]{20,}\b',
        'AWS access key': r'\bAKIA[0-9A-Z]{16}\b',
    }
    scanned, skipped, findings = 0, [], []
    for entry in bundle.infolist():
        if entry.is_dir() or not entry.filename.lower().endswith(text_extensions):
            continue
        if entry.file_size > 10_000_000:
            skipped.append(entry.filename)
            continue
        content = bundle.read(entry).decode('utf-8-sig', errors='replace')
        scanned += 1
        for label, pattern in content_patterns.items():
            if re.search(pattern, content):
                findings.append((label, entry.filename))
    if findings:
        raise SystemExit('Potential sensitive content (values omitted): ' + ', '.join(f'{label}: {name}' for label, name in findings))
    print(f'Limited sensitive-content scan: {scanned} text files, {len(skipped)} oversized files skipped.')
