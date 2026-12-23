#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
refresh-sources.py - checks the source manifest (offline) and helps a person refresh it.

--check is offline and read-only, so an audit may run it. --refresh is HUMAN-RUN ONLY:
never run it from an audit, a hook, CI or an agent.

Checks and refreshes the external wordlist sources of the red-team library
(library/sources.json). Refreshing is a supply-chain step: a person reviews the
diff and commits the result. This script never writes sources.json or the
subset files (scanner-paths.txt) and never modifies a tracked file.

Manifest (library/sources.json), schema 1:
  {"schema": 1,
   "reviewedOn": "2026-12-18",           optional YYYY-MM-DD: the date a person last compared
                                         the catalogue with its sources
   "sources": [ {
      "name": "seclists-paths",          unique, non-empty
      "kind": "wordlist" | "checklist" | "reference",
      "url": "https://...",
      "license": "MIT",                  one of LICENSES, or "LicenseRef-<name>" (see below)
      "licenseNote": "MITRE ATT&CK Terms of Use"  optional human-readable terms name
      "pinnedVersion": "2024.1" | null,  a tag or commit the URL points at
      "retrievedOn": "2026-12-18" | null, YYYY-MM-DD (null = never retrieved)
      "fetchedAtAuditTime": false,       must be false: audits never fetch
      "sha256": "<64 hex>" | null,       optional; recorded by a human after --refresh
      "subsetFile": "scanner-paths.txt"  optional for wordlist sources (default shown)
  } ] }

Licences: an SPDX identifier from LICENSES, or a "LicenseRef-<name>" identifier
for terms that have no SPDX id (MITRE, NVD, OSV, GitHub Advisory, Microsoft,
Front Door). A LicenseRef- entry should carry "licenseNote" with the human-readable
terms name. "LicenseRef-Unverified" means the licence has not been checked by a
person; it is reported as a WARN flag until a human replaces it.

Extra keys (for example "usage") are allowed and ignored. A pinnedVersion of
null, an empty string or "unpinned" counts as unpinned.

Modes
  --check (default)  Offline. Validates the manifest and prints a table of
                     sources with pinnedVersion and retrievedOn. Sources that
                     are unpinned or older than 180 days are flagged as WARN.
                     Prints "WARN catalogue review overdue" when reviewedOn is
                     absent or older than 90 days. Warnings do not change the
                     exit code; an audit reports the overdue line as a finding.
                     Exit 1 only when the manifest is invalid.
  --refresh NAME     Fetches the URL of one wordlist source over HTTPS only
                     (no redirect to another host, 5 MB cap, 30 s timeout, no
                     credentials, User-Agent redteam-library-refresh). Keeps
                     the raw download in .ai/tmp/refresh/NAME/DATE/ (gitignored),
                     prints a unified diff against the current subset file, and
                     prints the manifest fields to record (pinnedVersion,
                     retrievedOn, sha256). Changes no tracked file.
  --self-test        Runs the offline validation and redirect rules on in-memory
                     fixtures. Never touches the network.

Usage:
    python refresh-sources.py [--check]
    python refresh-sources.py --refresh NAME
    python refresh-sources.py --self-test
"""

import argparse
import copy
import datetime
import difflib
import hashlib
import io
import json
import re
import sys
from pathlib import Path
from urllib.error import URLError
from urllib.parse import urlparse
from urllib.request import HTTPRedirectHandler, Request, build_opener

if sys.platform == "win32":
    sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding="utf-8")
    sys.stderr = io.TextIOWrapper(sys.stderr.buffer, encoding="utf-8")

SCRIPT_DIR = Path(__file__).resolve().parent
LIBRARY_DIR = SCRIPT_DIR.parent
REPO_ROOT = SCRIPT_DIR.parents[4]  # scripts -> library -> red-team-code-audit -> skills -> .ai -> repo root
MANIFEST = LIBRARY_DIR / "sources.json"
REFRESH_ROOT = REPO_ROOT / ".ai" / "tmp" / "refresh"

SCHEMA = 1
REFRESHABLE_KIND = "wordlist"
# SPDX identifiers, plus LicenseRef-<name> for terms without an SPDX id. Free-text licence names are rejected
# so that every entry is machine-checkable.
LICENSES = {
    "MIT", "Apache-2.0", "BSD-2-Clause", "BSD-3-Clause", "ISC", "MPL-2.0", "CC0-1.0",
    "Unlicense", "CC-BY-4.0", "CC-BY-SA-4.0",
}
LICENSEREF_PREFIX = "LicenseRef-"
LICENSEREF_RX = re.compile(r"^LicenseRef-[A-Za-z0-9][A-Za-z0-9.-]*$")
UNVERIFIED_LICENSE = "LicenseRef-Unverified"
REQUIRED_KEYS = ("name", "kind", "url", "license", "pinnedVersion", "retrievedOn", "fetchedAtAuditTime")
DEFAULT_SUBSET = "scanner-paths.txt"
UNPINNED_VALUES = (None, "", "unpinned")
SHA_RX = re.compile(r"^[0-9a-f]{64}$")
MAX_AGE_DAYS = 180
MAX_REVIEW_AGE_DAYS = 90
MAX_BYTES = 5 * 1024 * 1024
TIMEOUT_SECONDS = 30
USER_AGENT = "redteam-library-refresh"
MOVING_REFS = ("/main/", "/master/", "/HEAD/", "/develop/")


# ─── Offline validation ──────────────────────────────────────────────────────

def validate_manifest(manifest):
    """Return a list of error strings. An empty list means the manifest is valid."""
    errors = []
    if not isinstance(manifest, dict):
        return ["manifest is not a JSON object"]
    if manifest.get("schema") != SCHEMA:
        errors.append(f"schema must be {SCHEMA}")
    reviewed = manifest.get("reviewedOn")
    if reviewed is not None:
        try:
            if datetime.date.fromisoformat(reviewed) > datetime.date.today():
                errors.append("reviewedOn must not be in the future")
        except (TypeError, ValueError):
            errors.append("reviewedOn must be a YYYY-MM-DD date or null")
    sources = manifest.get("sources")
    if not isinstance(sources, list) or not sources:
        return errors + ["sources must be a non-empty list"]

    seen = set()
    for i, src in enumerate(sources):
        where = f"sources[{i}]"
        if not isinstance(src, dict):
            errors.append(f"{where} is not an object")
            continue
        missing = [k for k in REQUIRED_KEYS if k not in src]
        if missing:
            errors.append(f"{where} is missing {', '.join(missing)}")
            continue
        name = src["name"]
        where = f"sources[{i}] ({name})"
        if not isinstance(name, str) or not name.strip():
            errors.append(f"sources[{i}]: name must be a non-empty string")
        elif name in seen:
            errors.append(f"{where}: duplicate name")
        seen.add(name)
        if not isinstance(src["kind"], str) or not src["kind"].strip():
            errors.append(f"{where}: kind must be a non-empty string")
        lic = src["license"]
        if not (lic in LICENSES or (isinstance(lic, str) and LICENSEREF_RX.match(lic))):
            errors.append(f"{where}: license {lic!r} is not an SPDX id or a LicenseRef-<name> id")
        if "licenseNote" in src and (not isinstance(src["licenseNote"], str) or not src["licenseNote"].strip()):
            errors.append(f"{where}: licenseNote must be a non-empty string when present")
        url = src["url"]
        parsed = urlparse(url) if isinstance(url, str) else None
        if not parsed or parsed.scheme != "https" or not parsed.hostname:
            errors.append(f"{where}: url must be an https URL")
        if src["fetchedAtAuditTime"] is not False:
            errors.append(f"{where}: fetchedAtAuditTime must be false")
        pinned = src["pinnedVersion"]
        if pinned is not None and not isinstance(pinned, str):
            errors.append(f"{where}: pinnedVersion must be a string or null")
        sha = src.get("sha256")
        if sha is not None and (not isinstance(sha, str) or not SHA_RX.match(sha)):
            errors.append(f"{where}: sha256 must be 64 lowercase hex characters or null")
        retrieved = src["retrievedOn"]
        if retrieved is not None:
            try:
                datetime.date.fromisoformat(retrieved)
            except (TypeError, ValueError):
                errors.append(f"{where}: retrievedOn must be a YYYY-MM-DD date or null")
        if "subsetFile" in src and (not isinstance(src["subsetFile"], str) or not src["subsetFile"]):
            errors.append(f"{where}: subsetFile must be a non-empty path")
    return errors


def review_warning(manifest, today):
    """Return the overdue line for a valid manifest, or None when the catalogue review is recent."""
    reviewed = manifest.get("reviewedOn")
    if reviewed is None:
        return "WARN catalogue review overdue: no reviewedOn date is recorded in sources.json"
    age = (today - datetime.date.fromisoformat(reviewed)).days
    if age > MAX_REVIEW_AGE_DAYS:
        return (f"WARN catalogue review overdue: last reviewed on {reviewed}, {age} days ago "
                f"(maximum {MAX_REVIEW_AGE_DAYS})")
    return None


def source_flags(src, today):
    """Return warning flags for a valid source: unpinned, stale, or no hash recorded."""
    flags = []
    if src["pinnedVersion"] in UNPINNED_VALUES:
        flags.append("unpinned")
    if src["retrievedOn"] is None:
        flags.append("never retrieved")
    else:
        age = (today - datetime.date.fromisoformat(src["retrievedOn"])).days
        if age > MAX_AGE_DAYS:
            flags.append(f"older than {MAX_AGE_DAYS} days ({age})")
    if src["kind"] == REFRESHABLE_KIND and not src.get("sha256"):
        flags.append("no sha256")
    if src["license"] == UNVERIFIED_LICENSE:
        flags.append("licence unverified")
    return flags


def is_allowed_redirect(expected_host, url):
    """A redirect is allowed only to HTTPS on the same host, without credentials."""
    parsed = urlparse(url)
    return parsed.scheme == "https" and parsed.hostname == expected_host and not parsed.username and not parsed.password


def print_table(sources, today):
    headers = ["Name", "Kind", "License", "PinnedVersion", "RetrievedOn", "Flags"]
    rows = []
    for src in sources:
        flags = source_flags(src, today)
        rows.append([src["name"], src["kind"], src["license"], src["pinnedVersion"] or "-",
                     src["retrievedOn"], "; ".join(flags) if flags else "ok"])
    widths = [len(h) for h in headers]
    for r in rows:
        widths = [max(w, len(str(c))) for w, c in zip(widths, r)]

    def fmt(r):
        return "  ".join(str(c).ljust(w) for c, w in zip(r, widths)).rstrip()

    print(fmt(headers))
    print("  ".join("-" * w for w in widths))
    for r in rows:
        print(fmt(r))


# ─── Human-run refresh ───────────────────────────────────────────────────────

class _SameHostRedirect(HTTPRedirectHandler):
    def __init__(self, host):
        super().__init__()
        self.host = host

    def redirect_request(self, req, fp, code, msg, headers, newurl):
        if not is_allowed_redirect(self.host, newurl):
            raise URLError(f"redirect refused (other host or not HTTPS): {urlparse(newurl).hostname}")
        return super().redirect_request(req, fp, code, msg, headers, newurl)


def fetch(url):
    host = urlparse(url).hostname
    opener = build_opener(_SameHostRedirect(host))
    request = Request(url, headers={"User-Agent": USER_AGENT})
    with opener.open(request, timeout=TIMEOUT_SECONDS) as response:
        final_host = urlparse(response.geturl()).hostname
        if final_host != host:
            raise URLError("final host differs from the manifest host")
        data = response.read(MAX_BYTES + 1)
    if len(data) > MAX_BYTES:
        raise URLError("download exceeds the 5 MB cap")
    return data


def find_source(manifest, name):
    for src in manifest["sources"]:
        if src.get("name") == name:
            return src
    return None


def refresh(name, manifest):
    src = find_source(manifest, name)
    if src is None:
        print(f"error: no source named {name} in sources.json", file=sys.stderr)
        return 2
    if src["kind"] != REFRESHABLE_KIND:
        print("error: --refresh only handles wordlist sources", file=sys.stderr)
        return 2
    subset_name = src.get("subsetFile", DEFAULT_SUBSET)
    parsed = urlparse(src["url"])
    if parsed.scheme != "https" or not parsed.hostname or parsed.username or parsed.password:
        print("error: manifest URL must be HTTPS without credentials", file=sys.stderr)
        return 2
    if any(marker in src["url"] for marker in MOVING_REFS):
        print("warning: the URL points at a moving branch; pin a tag or commit in the URL before recording it")

    try:
        data = fetch(src["url"])
    except (URLError, OSError, ValueError) as exc:
        print(f"error: download failed: {exc}", file=sys.stderr)
        return 1

    today = datetime.date.today().isoformat()
    safe_name = re.sub(r"[^a-z0-9-]+", "-", name.lower()).strip("-") or "source"
    out_dir = REFRESH_ROOT / safe_name / today
    out_dir.mkdir(parents=True, exist_ok=True)
    file_name = Path(parsed.path).name or "download.txt"
    raw_path = out_dir / file_name
    raw_path.write_bytes(data)
    digest = hashlib.sha256(data).hexdigest()

    subset = LIBRARY_DIR / subset_name
    old = subset.read_text(encoding="utf-8", errors="replace").splitlines() if subset.exists() else []
    new = data.decode("utf-8", errors="replace").splitlines()
    diff = list(difflib.unified_diff(old, new, fromfile=f"current {subset_name}",
                                     tofile=f"downloaded {file_name}", lineterm=""))

    print(f"Raw download: {raw_path}")
    print(f"Bytes: {len(data)}  SHA-256: {digest}")
    print()
    if diff:
        for line in diff:
            print(line)
    else:
        print("No difference from the current subset file.")
    print()
    print("Record in sources.json (human review, then commit):")
    print(f'  "pinnedVersion": "<tag or commit the URL points at>",')
    print(f'  "retrievedOn": "{today}",')
    print(f'  "sha256": "{digest}"')
    print("Nothing was written to a tracked file.")
    return 0


# ─── Self-test ───────────────────────────────────────────────────────────────

def good_manifest():
    return {
        "schema": 1,
        "reviewedOn": datetime.date.today().isoformat(),
        "sources": [{
            "name": "example-wordlist",
            "kind": "wordlist",
            "url": "https://example.invalid/wordlists/paths.txt",
            "license": "MIT",
            "pinnedVersion": "v1.0.0",
            "retrievedOn": datetime.date.today().isoformat(),
            "sha256": "a" * 64,
            "fetchedAtAuditTime": False,
            "subsetFile": "scanner-paths.txt",
        }],
    }


def run_self_test():
    failures = []
    passed = 0

    def expect(label, condition):
        nonlocal passed
        if condition:
            passed += 1
        else:
            failures.append(label)

    base = good_manifest()
    expect("good manifest is valid", validate_manifest(base) == [])

    # Each mutation receives a fresh copy of the manifest and edits it in place.
    bad_cases = {
        "schema 2": lambda m: m.__setitem__("schema", 2),
        "bad reviewedOn": lambda m: m.__setitem__("reviewedOn", "18-12-2026"),
        "bad reviewedOn type": lambda m: m.__setitem__("reviewedOn", 20261218),
        "reviewedOn in the future": lambda m: m.__setitem__(
            "reviewedOn", (datetime.date.today() + datetime.timedelta(days=2)).isoformat()),
        "no sources": lambda m: m.__setitem__("sources", []),
        "missing fetchedAtAuditTime": lambda m: m["sources"][0].pop("fetchedAtAuditTime"),
        "license not allowed": lambda m: m["sources"][0].__setitem__("license", "WTFPL"),
        "fetchedAtAuditTime true": lambda m: m["sources"][0].__setitem__("fetchedAtAuditTime", True),
        "http URL": lambda m: m["sources"][0].__setitem__("url", "http://example.invalid/paths.txt"),
        "bad retrievedOn": lambda m: m["sources"][0].__setitem__("retrievedOn", "18-12-2026"),
        "bad sha256": lambda m: m["sources"][0].__setitem__("sha256", "XYZ"),
        "bad sha256 type": lambda m: m["sources"][0].__setitem__("sha256", 12),
        "free-text license": lambda m: m["sources"][0].__setitem__("license", "CC BY-SA 4.0"),
        "empty name": lambda m: m["sources"][0].__setitem__("name", "  "),
        "LicenseRef with a space": lambda m: m["sources"][0].__setitem__("license", "LicenseRef-Bad Name"),
        "LicenseRef with no name": lambda m: m["sources"][0].__setitem__("license", "LicenseRef-"),
        "LicenseRef prefix in lower case": lambda m: m["sources"][0].__setitem__("license", "licenseref-Terms"),
        "empty licenseNote": lambda m: m["sources"][0].__setitem__("licenseNote", "  "),
        "non-string licenseNote": lambda m: m["sources"][0].__setitem__("licenseNote", 7),
    }
    for label, mutate_manifest in bad_cases.items():
        m = copy.deepcopy(base)
        mutate_manifest(m)
        expect(f"invalid manifest rejected: {label}", len(validate_manifest(m)) > 0)

    proprietary = copy.deepcopy(base)
    proprietary["sources"][0].update({"license": "LicenseRef-Proprietary-Terms",
                                      "licenseNote": "Example Terms of Use"})
    expect("LicenseRef id with licenseNote is valid", validate_manifest(proprietary) == [])
    no_note = copy.deepcopy(base)
    no_note["sources"][0]["license"] = "LicenseRef-Proprietary-Terms"
    expect("LicenseRef id without licenseNote is valid (note is optional)",
           validate_manifest(no_note) == [])
    expect("LicenseRef id is not an unverified flag",
           not any("unverified" in f for f in source_flags(proprietary["sources"][0], datetime.date.today())))

    unverified = copy.deepcopy(base)
    unverified["sources"][0]["license"] = "LicenseRef-Unverified"
    expect("LicenseRef-Unverified passes validation", validate_manifest(unverified) == [])
    expect("LicenseRef-Unverified is flagged",
           "licence unverified" in source_flags(unverified["sources"][0], datetime.date.today()))

    dup = copy.deepcopy(base)
    dup["sources"].append(copy.deepcopy(dup["sources"][0]))
    expect("duplicate name rejected", any("duplicate" in e for e in validate_manifest(dup)))

    today = datetime.date.today()
    flagged = copy.deepcopy(base)
    flagged["sources"][0]["pinnedVersion"] = None
    expect("unpinned source is flagged", "unpinned" in source_flags(flagged["sources"][0], today))

    old = copy.deepcopy(base)
    old["sources"][0]["retrievedOn"] = (today - datetime.timedelta(days=200)).isoformat()
    expect("source older than 180 days is flagged",
           any("older than" in f for f in source_flags(old["sources"][0], today)))

    no_review = copy.deepcopy(base)
    no_review.pop("reviewedOn")
    expect("manifest without reviewedOn is valid", validate_manifest(no_review) == [])
    expect("missing reviewedOn is overdue", "review overdue" in (review_warning(no_review, today) or ""))
    expect("review of today is not overdue", review_warning(base, today) is None)
    for days, overdue in ((90, False), (91, True)):
        aged = copy.deepcopy(base)
        aged["reviewedOn"] = (today - datetime.timedelta(days=days)).isoformat()
        expect(f"review {days} days ago is {'overdue' if overdue else 'not overdue'}",
               (review_warning(aged, today) is not None) == overdue)

    expect("pinned, hashed, fresh source has no flags",
           source_flags(base["sources"][0], today) == [])

    expect("redirect to same host over HTTPS allowed",
           is_allowed_redirect("example.invalid", "https://example.invalid/other/paths.txt"))
    expect("redirect to another host refused",
           not is_allowed_redirect("example.invalid", "https://other.invalid/paths.txt"))
    expect("redirect to http refused",
           not is_allowed_redirect("example.invalid", "http://example.invalid/paths.txt"))
    expect("redirect with credentials refused",
           not is_allowed_redirect("example.invalid", "https://user:pw@example.invalid/paths.txt"))

    for failure in failures:
        print(f"FAIL  {failure}")
    print(f"self-test: {passed}/{passed + len(failures)} checks passed")
    return 0 if not failures else 1


# ─── CLI ─────────────────────────────────────────────────────────────────────

def main(argv=None):
    parser = argparse.ArgumentParser(
        description=("Checks the red-team source manifest and the catalogue review date (default, offline) or, with "
                     "--refresh NAME, fetches one wordlist source and shows a diff. --refresh is HUMAN-RUN ONLY: never "
                     "in an audit, hook or CI. Never writes sources.json or scanner-paths.txt."))
    group = parser.add_mutually_exclusive_group()
    group.add_argument("--check", action="store_true", help="offline manifest check (default)")
    group.add_argument("--refresh", metavar="NAME", help="HUMAN-RUN ONLY: fetch one wordlist source and show a diff")
    group.add_argument("--self-test", action="store_true", help="run the offline validation on fixtures")
    args = parser.parse_args(argv)

    if args.self_test:
        return run_self_test()

    if not MANIFEST.is_file():
        print(f"error: manifest not found: {MANIFEST}", file=sys.stderr)
        return 1
    try:
        manifest = json.loads(MANIFEST.read_text(encoding="utf-8"))
    except (OSError, ValueError) as exc:
        print(f"error: cannot read manifest: {exc}", file=sys.stderr)
        return 1

    errors = validate_manifest(manifest)
    if errors:
        for err in errors:
            print(f"ERROR {err}", file=sys.stderr)
        return 1

    if args.refresh:
        return refresh(args.refresh, manifest)

    today = datetime.date.today()
    print_table(manifest["sources"], today)
    warnings = sum(1 for src in manifest["sources"] if source_flags(src, today))
    print()
    overdue = review_warning(manifest, today)
    if overdue:
        print(overdue)
    print(f"Manifest valid. {len(manifest['sources'])} sources, {warnings} with warnings.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
