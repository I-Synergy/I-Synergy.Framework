#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
dependency-audit.py - known vulnerable, deprecated and unsupported dependencies (catalogue ID RT-030).

A clean result is reported only when every check ran and could be read. A failed command, a missing restore, an
unreachable source, unreadable output, a lock file this script cannot audit, or a target with nothing to scan is
"Not run", never clean.

Checks:
  nuget-vulnerable    dotnet list <target> package --vulnerable --include-transitive --no-restore --format json
  nuget-deprecated    dotnet list <target> package --deprecated --include-transitive --no-restore --format json
  nuget-settings      NuGetAudit disabled, NU1901-NU1904 suppressed, NuGetAuditSuppress entries, a reduced
                      NuGetAuditMode or NuGetAuditLevel (project, props, targets, workflow and script files)
  runtime             dotnet sdk check: a target framework that is out of support, or whose newest installed
                      runtime on this machine misses a patch. The deployed runtime is not visible from here.
  npm-vulnerable      npm audit --json --package-lock-only, for every package-lock.json

Advisory data: only nuget.org is known to serve it. A target whose sources do not include nuget.org is reported as
Not run, because dotnet answers "no vulnerable packages" for a feed that has no advisory data.

Network: dotnet and npm contact the package sources configured in the target and send them package names and versions.
dotnet sdk check contacts Microsoft. dotnet also evaluates the project files, which is MSBuild code, so run this only
on code you would build. The script itself writes nothing, never restores and never installs. Restore the target first:
packages are read from its existing restore result, so a stale restore gives stale results.

Usage:
    python dependency-audit.py [--root PATH] [--timeout SECONDS] [--json]
    python dependency-audit.py --self-test        offline, runs no external command

Exit codes: 0 clean, 1 findings, 2 incomplete or usage error. Incomplete wins over findings: findings are still
printed, but the result must not be recorded as a finished check.
"""

import argparse
import io
import json
import os
import re
import shutil
import subprocess
import sys
from pathlib import Path
from urllib.parse import urlparse

if sys.platform == "win32":
    sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding="utf-8")
    sys.stderr = io.TextIOWrapper(sys.stderr.buffer, encoding="utf-8")

SEVERITY_RANK = {"Critical": 0, "High": 1, "Medium": 2, "Low": 3}
SEVERITY_NAMES = {"critical": "Critical", "high": "High", "moderate": "Medium", "medium": "Medium", "low": "Low",
                  "info": "Low"}
SKIP_DIRS = {".git", ".vs", "node_modules", "bin", "obj", "__pycache__", "worktrees"}
SKIP_PATHS = (".ai/tmp",)
SOLUTION_EXT = (".sln", ".slnx")
PROJECT_EXT = (".csproj", ".fsproj", ".vbproj")
MSBUILD_EXT = PROJECT_EXT + (".props", ".targets")
COMMAND_EXT = (".yml", ".yaml", ".ps1", ".sh", ".cmd", ".bat")
UNSUPPORTED_LOCKS = {"yarn.lock": "yarn", "pnpm-lock.yaml": "pnpm", "bun.lock": "bun", "bun.lockb": "bun",
                     "packages.config": "NuGet packages.config"}
ADVISORY_HOSTS = {"api.nuget.org", "www.nuget.org"}
DEFAULT_TIMEOUT = 300

COMMENT_RX = re.compile(r"<!--.*?-->", re.S)
AUDIT_OFF_RX = re.compile(r"<NuGetAudit\b[^>]*>\s*(?:false|disable)\s*</NuGetAudit>|\bNuGetAudit=(?:false|disable)\b", re.I)
SUPPRESS_RX = re.compile(r"<NuGetAuditSuppress\b[^>]*\bInclude\s*=\s*[\"']([^\"']+)[\"']", re.I)
NOWARN_RX = re.compile(r"<NoWarn\b[^>]*>([^<]*)</NoWarn>|\bNoWarn\s*=\s*(\"[^\"]*\"|'[^']*'|\S+)", re.I)
AUDIT_CODE_RX = re.compile(r"\bNU190[1-4]\b|(?<!\w)190[1-4]\b", re.I)
MODE_RX = re.compile(r"<NuGetAuditMode\b[^>]*>\s*direct\s*<", re.I)
LEVEL_RX = re.compile(r"<NuGetAuditLevel\b[^>]*>\s*(moderate|high|critical)\s*<", re.I)
TFM_RX = re.compile(r"<TargetFrameworks?\b[^>]*>([^<]*)</TargetFrameworks?>", re.I)
MODERN_TFM_RX = re.compile(r"^net(\d+)\.(\d+)(?:-.*)?$", re.I)
CORE_TFM_RX = re.compile(r"^netcoreapp(\d+)\.(\d+)$", re.I)
RUNTIME_ROW_RX = re.compile(r"^(Microsoft\.\S+)\s+(\d+)\.(\d+)\.(\d+)(\S*)\s+(\S.*?)\s*$")


class NotRun(Exception):
    """A check could not be completed. A second argument carries findings made before it stopped."""


# ─── Helpers ─────────────────────────────────────────────────────────────────

def make(check, severity, title, location, evidence):
    return {"check": check, "severity": severity, "title": title, "location": location, "evidence": evidence}


def severity_name(value):
    # An unknown severity is not hidden: it counts as High.
    return SEVERITY_NAMES.get(str(value).lower(), "High")


def first_error(stdout, stderr):
    lines = [line.strip() for line in (stderr + "\n" + stdout).splitlines() if line.strip()]
    chosen = next((line for line in lines if "error" in line.lower()), lines[0] if lines else "no output")
    # Feed URLs can carry credentials.
    chosen = re.sub(r"(https?://)[^/\s@]+@", r"\1***@", chosen)
    return chosen if len(chosen) <= 240 else chosen[:237] + "..."


def run_command(args, cwd, timeout):
    """Return (exit code, stdout, stderr). Raises NotRun when the command cannot start or times out."""
    exe = shutil.which(args[0])
    if exe is None:
        raise NotRun(f"{args[0]} is not installed or not on PATH")
    env = dict(os.environ, MSBUILDDISABLENODEREUSE="1", DOTNET_CLI_UI_LANGUAGE="en", DOTNET_NOLOGO="1",
               DOTNET_CLI_TELEMETRY_OPTOUT="1", NO_COLOR="1")
    try:
        done = subprocess.run([exe] + args[1:], cwd=str(cwd), env=env, capture_output=True, timeout=timeout,
                              stdin=subprocess.DEVNULL)
    except subprocess.TimeoutExpired:
        raise NotRun(f"timed out after {timeout} seconds")
    except OSError as exc:
        raise NotRun(f"could not start: {exc}")
    return done.returncode, done.stdout.decode("utf-8", "replace"), done.stderr.decode("utf-8", "replace")


def discover(root):
    """Return the relevant files under root, grouped by kind."""
    found = {"solutions": [], "projects": [], "settings": [], "npm": [], "unsupported": []}
    for dirpath, dirnames, filenames in os.walk(root):
        rel_dir = os.path.relpath(dirpath, root).replace("\\", "/")
        dirnames[:] = sorted(
            d for d in dirnames
            if d not in SKIP_DIRS and (d if rel_dir == "." else f"{rel_dir}/{d}") not in SKIP_PATHS)
        for name in sorted(filenames):
            path = Path(dirpath) / name
            low = name.lower()
            if low.endswith(SOLUTION_EXT):
                found["solutions"].append(path)
            if low.endswith(PROJECT_EXT):
                found["projects"].append(path)
            if low.endswith(MSBUILD_EXT + COMMAND_EXT):
                found["settings"].append(path)
            if low == "package-lock.json":
                found["npm"].append(path)
            if low in UNSUPPORTED_LOCKS:
                found["unsupported"].append((path, UNSUPPORTED_LOCKS[low]))
    return found


def path_key(path):
    return os.path.normcase(os.path.realpath(str(path)))


# ─── Parsers ─────────────────────────────────────────────────────────────────

def parse_nuget(mode, code, stdout, stderr):
    """Parse one dotnet list result. Returns (findings, covered project paths). Raises NotRun when unreliable."""
    start = stdout.find("{")
    if start < 0:
        raise NotRun(first_error(stdout, stderr))
    try:
        data = json.loads(stdout[start:])
    except ValueError:
        raise NotRun("output is not valid JSON" if code == 0 else first_error(stdout, stderr))
    if not isinstance(data, dict):
        raise NotRun("output has an unexpected shape")
    problems = [p for p in data.get("problems") or [] if isinstance(p, dict)]
    if problems:
        raise NotRun(first_error("", "\n".join(str(p.get("text", "unnamed problem")) for p in problems)))
    if code != 0:
        raise NotRun(f"exit code {code}: {first_error('', stderr)}")
    projects = data.get("projects")
    if data.get("version") != 1 or not isinstance(projects, list) or not projects:
        raise NotRun("output lists no projects, or uses an unknown format version")
    hosts = {urlparse(str(s)).hostname for s in data.get("sources") or []}
    if not hosts & ADVISORY_HOSTS:
        raise NotRun("no configured source is known to serve advisory data (nuget.org is not among the sources), "
                     "so an empty result proves nothing")

    findings, covered = [], []
    for project in projects:
        path = project.get("path") if isinstance(project, dict) else None
        if not path:
            raise NotRun("output has a project without a path")
        covered.append(path)
        for framework in project.get("frameworks") or []:
            packages = [(p, "direct") for p in framework.get("topLevelPackages") or []]
            packages += [(p, "transitive") for p in framework.get("transitivePackages") or []]
            for package, kind in packages:
                label = f"{package.get('id')} {package.get('resolvedVersion')} ({kind}, {framework.get('framework')})"
                if mode == "vulnerable":
                    for item in package.get("vulnerabilities") or []:
                        findings.append(make("nuget-vulnerable", severity_name(item.get("severity")),
                                             "package with a known vulnerability", path,
                                             f"{label}: {item.get('advisoryurl')}"))
                else:
                    reasons = package.get("deprecationReasons") or []
                    if not reasons:
                        continue
                    alternative = package.get("alternativePackage") or {}
                    hint = f"; use {alternative.get('id')}" if alternative.get("id") else ""
                    findings.append(make("nuget-deprecated", "Medium" if "CriticalBugs" in reasons else "Low",
                                         "deprecated package", path, f"{label}: {', '.join(reasons)}{hint}"))
    return findings, covered


def parse_npm(code, stdout, stderr, location):
    try:
        data = json.loads(stdout)
    except ValueError:
        raise NotRun(first_error(stdout, stderr))
    if not isinstance(data, dict) or "error" in data or not isinstance(data.get("vulnerabilities"), dict) \
            or not isinstance((data.get("metadata") or {}).get("vulnerabilities"), dict):
        raise NotRun(first_error("", stderr or str(data.get("message") if isinstance(data, dict) else "unexpected")))
    findings = []
    for name, item in sorted(data["vulnerabilities"].items()):
        urls = [v["url"] for v in item.get("via") or [] if isinstance(v, dict) and v.get("url")]
        via = [v for v in item.get("via") or [] if isinstance(v, str)]
        findings.append(make("npm-vulnerable", severity_name(item.get("severity")),
                             "package with a known vulnerability", location,
                             f"{name} {item.get('range')}: {', '.join(urls) or 'through ' + ', '.join(via)}"))
    if data["metadata"]["vulnerabilities"].get("total") and not findings:
        raise NotRun("npm reports vulnerabilities that it does not list")
    if code != 0 and not findings:
        raise NotRun(f"exit code {code}: {first_error('', stderr)}")
    return findings


def target_versions(texts):
    """Return the (major, minor) pairs of modern .NET targets in the given MSBuild texts."""
    found = set()
    for text in texts:
        for match in TFM_RX.finditer(COMMENT_RX.sub("", text)):
            for tfm in match.group(1).split(";"):
                m = MODERN_TFM_RX.match(tfm.strip()) or CORE_TFM_RX.match(tfm.strip())
                if m:
                    found.add((int(m.group(1)), int(m.group(2))))
    return found


def parse_sdk_check(code, stdout, stderr, targets):
    """Judge only the frameworks the target uses, by the newest installed patch of each runtime."""
    if code != 0:
        raise NotRun(first_error(stdout, stderr))
    newest = {}
    for line in stdout.splitlines():
        m = RUNTIME_ROW_RX.match(line)
        if not m:
            continue
        key = (m.group(1), int(m.group(2)), int(m.group(3)))
        # A preview suffix sorts below the release with the same number.
        rank = (int(m.group(4)), m.group(5) == "")
        if key not in newest or rank > newest[key][0]:
            newest[key] = (rank, m.group(4) + m.group(5), m.group(6))
    if not newest:
        raise NotRun("no runtime rows in the output")
    findings, missing = [], []
    for major, minor in sorted(targets):
        rows = {k[0]: v for k, v in newest.items() if k[1:] == (major, minor)}
        if not rows:
            missing.append(f"{major}.{minor}")
            continue
        for name, (_, patch, status) in sorted(rows.items()):
            version = f"{name} {major}.{minor}.{patch}"
            low = status.lower()
            if "out of support" in low:
                findings.append(make("runtime", "High", "target framework is out of support", f"net{major}.{minor}",
                                     f"{version}: {status}"))
            elif "is available" in low:
                findings.append(make("runtime", "Medium", "newest installed runtime misses a patch (this machine)",
                                     f"net{major}.{minor}", f"{version}: {status}"))
            elif "up to date" not in low:
                raise NotRun(f"unknown status for {version}: {status}", findings)
    if missing:
        raise NotRun("no installed runtime to judge target framework " + ", ".join(missing), findings)
    return findings


def check_settings(rel, text):
    """Find settings that switch off or narrow the NuGet audit."""
    findings = []
    if rel.lower().endswith(MSBUILD_EXT):
        text = COMMENT_RX.sub(lambda m: "\n" * m.group(0).count("\n"), text)

    def add(severity, title, match):
        line = text.count("\n", 0, match.start()) + 1
        findings.append(make("nuget-settings", severity, title, f"{rel}:{line}", " ".join(match.group(0).split())[:160]))

    for m in AUDIT_OFF_RX.finditer(text):
        add("High", "NuGet audit is disabled", m)
    for m in NOWARN_RX.finditer(text):
        if AUDIT_CODE_RX.search(m.group(1) or m.group(2) or ""):
            add("High", "NuGet audit warnings (NU1901-NU1904) are suppressed", m)
    for m in SUPPRESS_RX.finditer(text):
        add("Medium", "one advisory is suppressed; check that the reason still holds", m)
    for m in MODE_RX.finditer(text):
        add("Medium", "NuGet audit covers direct packages only", m)
    for m in LEVEL_RX.finditer(text):
        add("Low", f"NuGet audit ignores advisories below {m.group(1).lower()}", m)
    return findings


# ─── Driver ──────────────────────────────────────────────────────────────────

def list_packages(target, mode, runner, timeout):
    args = ["dotnet", "list", str(target), "package", f"--{mode}", "--include-transitive", "--format", "json"]
    code, out, err = runner(args + ["--no-restore"], target.parent, timeout)
    if code != 0 and re.search(r"(unrecognized|unknown)[^\n]*--no-restore", out + err, re.I):
        # SDKs before .NET 10 have no such option and never restore here.
        code, out, err = runner(args, target.parent, timeout)
    return parse_nuget(mode, code, out, err)


def audit(root, timeout, runner=run_command):
    """Run every check. Returns (findings, not_run, ran)."""
    files = discover(root)
    findings, not_run, ran = [], [], []

    def rel(path):
        try:
            return Path(os.path.realpath(path)).relative_to(os.path.realpath(root)).as_posix()
        except ValueError:
            return str(path)

    def skipped(check, target, reason):
        not_run.append({"check": check, "target": target, "reason": reason})

    texts = {}
    for path in files["settings"]:
        try:
            texts[path] = path.read_bytes().decode("utf-8-sig", "replace")
        except OSError as exc:
            skipped("nuget-settings", rel(path), f"cannot read: {exc.strerror}")
            continue
        findings += check_settings(rel(path), texts[path])

    if files["projects"]:
        ran.append("nuget-settings")
        for mode in ("vulnerable", "deprecated"):
            check = f"nuget-{mode}"
            covered = set()
            # A solution that fails is retried project by project, so one bad project does not hide the rest.
            # Every project that stays uncovered is then reported as Not run with its own reason.
            for solution in files["solutions"]:
                try:
                    hits, paths = list_packages(solution, mode, runner, timeout)
                except NotRun:
                    continue
                findings += hits
                covered |= {path_key(p) for p in paths}
            for project in files["projects"]:
                if path_key(project) in covered:
                    continue
                try:
                    hits, paths = list_packages(project, mode, runner, timeout)
                except NotRun as exc:
                    skipped(check, rel(project), str(exc.args[0]))
                    continue
                findings += hits
                covered |= {path_key(p) for p in paths}
            if covered:
                ran.append(f"{check} ({len(covered)} projects)")

        targets = target_versions(t for p, t in texts.items() if p.suffix.lower() in MSBUILD_EXT)
        if targets:
            try:
                findings += parse_sdk_check(*runner(["dotnet", "sdk", "check"], root, timeout), targets)
                ran.append("runtime")
            except NotRun as exc:
                findings += exc.args[1] if len(exc.args) > 1 else []
                skipped("runtime", "dotnet sdk check", str(exc.args[0]))
        else:
            skipped("runtime", "dotnet sdk check", "no literal .NET target framework found in the project files")
    elif files["solutions"]:
        skipped("nuget-vulnerable", "solution", "a solution exists but no project files were found")

    for lock in files["npm"]:
        try:
            code, out, err = runner(["npm", "audit", "--json", "--package-lock-only"], lock.parent, timeout)
            findings += parse_npm(code, out, err, rel(lock))
            ran.append(f"npm-vulnerable ({rel(lock)})")
        except NotRun as exc:
            skipped("npm-vulnerable", rel(lock), str(exc.args[0]))
    for path, kind in files["unsupported"]:
        skipped("other-packages", rel(path), f"{kind} is not audited by this script; audit it by hand")
    if not (files["projects"] or files["solutions"] or files["npm"] or files["unsupported"]):
        skipped("all", ".", "nothing to scan: no .NET project and no npm lock file found")

    unique = {}
    for f in findings:
        if os.path.isabs(f["location"]):
            f["location"] = rel(f["location"])
        unique[(f["check"], f["location"], f["evidence"])] = f
    ordered = sorted(unique.values(),
                     key=lambda f: (SEVERITY_RANK[f["severity"]], f["check"], f["location"], f["evidence"]))
    return ordered, not_run, ran


def exit_code(findings, not_run):
    return 2 if not_run else 1 if findings else 0


def report(root, findings, not_run, ran, as_json):
    code = exit_code(findings, not_run)
    result = {0: "Clean", 1: "Findings", 2: "Not run (incomplete)"}[code]
    if as_json:
        print(json.dumps({"root_name": root.name, "result": result, "exit_code": code, "ran": ran,
                          "not_run": not_run, "findings": findings}, indent=2, ensure_ascii=False))
        return code
    print(f"Dependency audit of {root.name}")
    print(f"Ran: {', '.join(ran) if ran else 'nothing'}")
    print()
    for f in findings:
        print(f"{f['severity']:<8}  {f['check']}  {f['location']}")
        print(f"          {f['title']}: {f['evidence']}")
    if not findings:
        print("No findings in the checks that ran.")
    if not_run:
        print()
        print("Not run (the result is incomplete, do not record it as a pass):")
        for item in not_run:
            print(f"  {item['check']}  {item['target']}: {item['reason']}")
    print()
    print(f"Result: {result}. {len(findings)} findings, {len(not_run)} checks not run. Exit {code}.")
    return code


# ─── Self-test ───────────────────────────────────────────────────────────────

NUGET_ORG = "https://api.nuget.org/v3/index.json"


def nuget_json(packages=None, sources=(NUGET_ORG,), **extra):
    project = {"path": "C:/repo/App.csproj"}
    if packages:
        project["frameworks"] = [{"framework": "net11.0", **packages}]
    return json.dumps({"version": 1, "sources": list(sources), "projects": [project], **extra})


def run_self_test():
    failures = []
    passed = 0

    def expect(label, condition):
        nonlocal passed
        if condition:
            passed += 1
        else:
            failures.append(label)

    def refuses(call, *args):
        try:
            call(*args)
        except NotRun:
            return True
        return False

    vulnerable = nuget_json({"transitivePackages": [{"id": "Acme.Lib", "resolvedVersion": "1.0.0", "vulnerabilities": [
        {"severity": "High", "advisoryurl": "https://example.invalid/a"}]}]})
    deprecated = nuget_json({"topLevelPackages": [{"id": "Acme.Old", "resolvedVersion": "1.0.0",
                                                   "deprecationReasons": ["Legacy"],
                                                   "alternativePackage": {"id": "Acme.New"}}]})
    hits, covered = parse_nuget("vulnerable", 0, vulnerable, "")
    expect("nuget: a transitive vulnerability is found",
           len(hits) == 1 and hits[0]["severity"] == "High" and covered == ["C:/repo/App.csproj"])
    expect("nuget: a clean result has no findings", parse_nuget("vulnerable", 0, nuget_json(), "")[0] == [])
    hits, _ = parse_nuget("deprecated", 0, deprecated, "")
    expect("nuget: a deprecated package names its replacement", len(hits) == 1 and "Acme.New" in hits[0]["evidence"])
    unknown = vulnerable.replace('"High"', '"Extreme"')
    expect("nuget: an unknown severity counts as High",
           parse_nuget("vulnerable", 0, unknown, "")[0][0]["severity"] == "High")
    for label, args in {
        "unreachable source": (1, "", "error: Unable to load the service index"),
        "missing restore": (1, nuget_json(problems=[{"level": "error", "text": "No assets file was found"}]), ""),
        "a problem with exit code 0": (0, nuget_json(problems=[{"level": "warning", "text": "x"}]), ""),
        "non-zero exit with valid JSON": (1, nuget_json(), ""),
        "broken JSON": (0, '{"version": 1, "projects": [', ""),
        "empty output": (0, "", ""),
        "no projects": (0, json.dumps({"version": 1, "sources": [NUGET_ORG], "projects": []}), ""),
        "unknown format version": (0, nuget_json().replace('"version": 1', '"version": 9'), ""),
        "only a feed without advisory data": (0, nuget_json(sources=["C:/feed"]), ""),
        "a look-alike host": (0, nuget_json(sources=["https://api.nuget.org.example.invalid/v3/index.json"]), ""),
    }.items():
        expect(f"nuget: {label} is Not run", refuses(parse_nuget, "vulnerable", *args))

    npm_meta = {"metadata": {"vulnerabilities": {"total": 0}}}
    npm_bad = {"vulnerabilities": {"acme": {"severity": "critical", "range": "<2",
                                            "via": [{"url": "https://example.invalid/b"}]}},
               "metadata": {"vulnerabilities": {"total": 1}}}
    expect("npm: a vulnerability is found", parse_npm(1, json.dumps(npm_bad), "", "x")[0]["severity"] == "Critical")
    expect("npm: a clean result has no findings",
           parse_npm(0, json.dumps({"vulnerabilities": {}, **npm_meta}), "", "x") == [])
    expect("npm: a registry error is Not run", refuses(parse_npm, 1, '{"message": "failed", "error": {}}', "", "x"))
    expect("npm: a failure with an empty list is Not run",
           refuses(parse_npm, 1, json.dumps({"vulnerabilities": {}, **npm_meta}), "", "x"))
    expect("npm: broken JSON is Not run", refuses(parse_npm, 0, "{", "", "x"))

    table = ("Microsoft.NETCore.App   9.0.23   .NET 9.0 is out of support.\n"
             "Microsoft.NETCore.App   10.0.8   Patch 10.0.16 is available.\n"
             "Microsoft.NETCore.App   10.0.16  Up to date.\n"
             "Microsoft.NETCore.App   11.0.1   Patch 11.0.2 is available.\n")
    expect("runtime: an old side-by-side patch is ignored", parse_sdk_check(0, table, "", {(10, 0)}) == [])
    expect("runtime: a missing patch is found", parse_sdk_check(0, table, "", {(11, 0)})[0]["severity"] == "Medium")
    expect("runtime: an unsupported framework is found",
           parse_sdk_check(0, table, "", {(9, 0)})[0]["severity"] == "High")
    expect("runtime: a framework that is not installed is Not run", refuses(parse_sdk_check, 0, table, "", {(12, 0)}))
    expect("runtime: a failed command is Not run",
           refuses(parse_sdk_check, 1, "", "Unable to get releases", {(11, 0)}))
    expect("runtime: an unknown status is Not run",
           refuses(parse_sdk_check, 0, table.replace("Up to date.", "Unknown"), "", {(10, 0)}))
    expect("target frameworks are read from both elements",
           target_versions(["<TargetFramework>net11.0</TargetFramework>",
                            "<TargetFrameworks>net10.0-android;netstandard2.0</TargetFrameworks>",
                            "<!-- <TargetFramework>net8.0</TargetFramework> -->"]) == {(11, 0), (10, 0)})

    for label, rel, text, bad in [
        ("disabled audit", "a.props", "<NuGetAudit>false</NuGetAudit>", True),
        ("enabled audit", "a.props", "<NuGetAudit>true</NuGetAudit>", False),
        ("commented-out setting", "a.props", "<!-- <NuGetAudit>false</NuGetAudit> -->", False),
        ("audit disabled on a command line", "ci.yml", "dotnet restore -p:NuGetAudit=false", True),
        ("suppressed audit code", "a.csproj", "<NoWarn>$(NoWarn);CS1591;NU1903</NoWarn>", True),
        ("unrelated suppressed code", "a.csproj", "<NoWarn>$(NoWarn);CS1591;NU1507</NoWarn>", False),
        ("suppressed code on a command line", "b.ps1", 'dotnet build "-p:NoWarn=NU1904"', True),
        ("suppressed advisory", "a.props", '<NuGetAuditSuppress Include="https://example.invalid/a" />', True),
        ("direct mode", "a.props", "<NuGetAuditMode>direct</NuGetAuditMode>", True),
        ("all mode with low level", "a.props",
         "<NuGetAuditMode>all</NuGetAuditMode><NuGetAuditLevel>low</NuGetAuditLevel>", False),
        ("raised level", "a.props", "<NuGetAuditLevel>high</NuGetAuditLevel>", True),
    ]:
        expect(f"settings: {label} is {'reported' if bad else 'not reported'}", bool(check_settings(rel, text)) == bad)

    expect("exit code: clean, findings, incomplete, and incomplete wins",
           [exit_code([], []), exit_code([1], []), exit_code([], [1]), exit_code([1], [1])] == [0, 1, 2, 2])
    expect("credentials in a feed URL are masked",
           "secret" not in first_error("", "error: https://user:secret@example.invalid/v3 failed"))

    for failure in failures:
        print(f"FAIL  {failure}")
    print(f"self-test: {passed}/{passed + len(failures)} checks passed")
    return 0 if not failures else 1


# ─── CLI ─────────────────────────────────────────────────────────────────────

def main(argv=None):
    parser = argparse.ArgumentParser(
        description="Audits .NET and npm dependencies for known vulnerabilities (RT-030). Restore the target first. "
                    "Contacts the package sources configured in the target.",
        epilog="Exit codes: 0 clean, 1 findings, 2 incomplete (never record exit 2 as a pass).")
    parser.add_argument("--root", default=".", help="folder to audit (default: the current directory)")
    parser.add_argument("--timeout", type=int, default=DEFAULT_TIMEOUT, help="seconds per command (default: 300)")
    parser.add_argument("--json", action="store_true", help="emit the result as JSON")
    parser.add_argument("--self-test", action="store_true", help="run the parsers on fixtures, offline, and exit")
    args = parser.parse_args(argv)

    if args.self_test:
        return run_self_test()
    root = Path(args.root).resolve()
    if not root.is_dir():
        print(f"error: root is not a directory: {root}", file=sys.stderr)
        return 2
    findings, not_run, ran = audit(root, args.timeout)
    return report(root, findings, not_run, ran, args.json)


if __name__ == "__main__":
    sys.exit(main())
