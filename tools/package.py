"""Make the installable ZIP from a finished build. Run through tools/class150.sh package."""
import json
import sys
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

ROOT = Path(__file__).resolve().parents[1]
build = Path(sys.argv[1]) / 'dvrt_class150'
info = json.loads((build / 'Info.json').read_text(encoding='utf-8-sig'))
info.update(DisplayName='DVRT Class 150 DMU', Author='DVRT', HomePage='https://github.com/james-taplin/dv-br-class150',
            ManagerVersion='0.27.3', AssemblyName='DVRTClass150.dll', EntryMethod='DVRTClass150.Main.Load',
            Requirements=['DVCustomCarLoader', 'PassengerJobs'], LoadAfter=['DVCustomCarLoader', 'PassengerJobs'])
files = {name: (build / name).read_bytes() for name in ('ccl_bundle', 'ccl_bundle.manifest', 'dvrt_class150', 'dvrt_class150.manifest')}
files['Info.json'] = (json.dumps(info, indent=2) + '\n').encode()
files['DVRTClass150.dll'] = (ROOT / 'build/helper/DVRTClass150.dll').read_bytes()
files['README.txt'] = (ROOT / 'package/README.txt').read_bytes()
files['TurboConfig.xml'] = (ROOT / 'package/TurboConfig.xml').read_bytes()
files['CREDITS.md'] = (ROOT / 'CREDITS.md').read_bytes()
files['LICENSE'] = (ROOT / 'LICENSE').read_bytes()
for path in sorted((ROOT / 'licence').iterdir()):
    files['licence/' + path.name] = path.read_bytes()
for path in sorted((ROOT / 'passengers').glob('*.json')):
    files['passengers/' + path.name] = path.read_bytes()
out = ROOT / 'build' / f"DVRT_Class150_{info['Version']}.zip"
if out.exists():
    sys.exit(f'{out} already exists')
with ZipFile(out, 'w', ZIP_DEFLATED) as z:
    for name in sorted(files):
        z.writestr('dvrt_class150/' + name, files[name])
print(out)
