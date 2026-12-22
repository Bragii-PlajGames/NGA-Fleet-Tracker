"""Review the v1.1.5 declared reader dependency graph without executing upstream build files.

Run build.ps1 first. Requires Python 3.10+ and Windows curl. Includes conditional
platforms and build dependencies. This is a source review, not a binary SBOM.
"""
from pathlib import Path
import ast, re, subprocess, hashlib
from zipfile import ZipFile

root = Path(__file__).resolve().parent
cache = root / "out/audit"
cache.mkdir(parents=True, exist_ok=True)
commit = "505386162a6bee93391ac344bda9edea646c5c3f"

def read(path):
    target = cache / path.replace("/", "_")
    if not target.exists():
        source = subprocess.check_output(["curl.exe", "-fsSL", "https://raw.githubusercontent.com/landaire/wows-toolkit/"+commit+"/"+path])
        if not source: raise ValueError(path)
        target.write_bytes(source)
    return target.read_text(encoding="utf8")

def strings(node):
    return [part.value for part in ast.walk(node) if isinstance(part, ast.Constant) and isinstance(part.value,str)]

def graph(path):
    rules = {}
    variables = {}
    for stmt in ast.parse(read(path)).body:
        if isinstance(stmt, ast.Assign):
            variables[stmt.targets[0].id] = stmt.value
        if isinstance(stmt, ast.Expr) and isinstance(stmt.value, ast.Call):
            call = stmt.value
            args = {a.arg:a.value for a in call.keywords}
            if 'name' in args:
                rules[args['name'].value] = call
    return rules,variables

def expand(node, variables, seen):
    yield from strings(node)
    for n in ast.walk(node):
        if isinstance(n,ast.Name) and n.id in variables and n.id not in seen:
            seen.add(n.id)
            yield from expand(variables[n.id],variables,seen)

pending = ["//crates/replayshark:replayshark_bin"]
seen = set()
graphs = {}
packages = set()
while pending:
    label = pending.pop()
    if label in seen: continue
    seen.add(label)
    folder,name = label.split(':')
    if folder not in graphs: graphs[folder] = graph(folder[2:]+"/BUCK")
    rules,variables = graphs[folder]
    call = rules[name]
    # Follow literal labels and named dependency lists across all platform branches.
    for s in expand(call, variables,set()):
        if s.startswith(':'): s = folder+s
        if re.fullmatch(r'//(?:third-party/rust|crates/[\w-]+):[\w.+-]+',s) and not s.endswith(('.crate','.git')):
            pending.append(s)
    for value in strings(call):
        archive = re.fullmatch(r":([\w-]+)-(\d+\.\d+\.\d+[.\w+-]*)\.crate", value)
        if archive:
            packages.add(" ".join(archive.groups()))
    for item in ast.walk(call):
        if isinstance(item,ast.Dict):
            info = {k.value:v.value for k,v in zip(item.keys,item.values) if isinstance(k,ast.Constant) and isinstance(v,ast.Constant)}
            if 'CARGO_PKG_NAME' in info and 'CARGO_PKG_VERSION' not in info:
                info['CARGO_PKG_VERSION'] = '.'.join(info['CARGO_PKG_VERSION_'+i] for i in ('MAJOR','MINOR','PATCH'))
            if 'CARGO_PKG_VERSION' in info and 'CARGO_PKG_NAME' in info:
                packages.add(info['CARGO_PKG_NAME']+' '+info['CARGO_PKG_VERSION'])

with ZipFile(root/'out/tools.zip') as zipfile:
    notices = zipfile.read("THIRD_PARTY_NOTICES.txt")
if hashlib.sha256(notices).hexdigest() != "7793f884273545c26d889833407d5b0e56ec01b3f33d50d10c61939b3de20c45":
    raise ValueError("Unexpected release notices")
licences = {}
text = notices.decode().replace('\r','')
for title,body in re.findall(r'^-{80}\n(.+)\n-{80}\n([\s\S]*?)(?=^-{80}|\Z)',text,re.M):
    for pkg in re.findall(r'^    ([\w-]+ \d+\.\d+\.\d+[+.\w-]*)\s*$',body,re.M):
        licences[pkg] = title.split(':')[0]

if packages - licences.keys():
    raise ValueError(sorted(packages - licences.keys()))
report = ['Package\tVersion\tToolkit notice heading']
for pkg in sorted(packages):
    report.append(pkg.replace(' ', '\t') + '\t' + licences[pkg])
report = "\n".join(report) + "\n"
output = cache / 'reader.tsv'
output.write_bytes(report.encode('utf8'))
if (root/'licenses/reader.tsv').read_bytes() != output.read_bytes():
    raise ValueError("Dependency inventory changed. Review out/audit/reader.tsv.")
print(f"{len(packages)} package versions matched to upstream notices.")
