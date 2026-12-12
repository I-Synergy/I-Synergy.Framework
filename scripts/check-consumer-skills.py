#!/usr/bin/env python3
"""Checks the consumer skills under skills/ against the code they describe.

Fails (exit 1) when:
- a C# block in a SKILL.md has no "<!-- example: NAME -->" marker directly above it, names a
  region that does not exist in the examples project, or differs from that region after
  normalising line endings and common indentation; or a region is not used by any skill;
- a library under src/ has no entry in skills/coverage.json, or the file names a library that
  does not exist;
- coverage.json maps a library to a skill that has no skills/<skill>/SKILL.md, or a skill has no
  library;
- a SKILL.md frontmatter lacks a name (equal to its folder) or a description;
- the examples project is missing, packable, a test project, not in the solution, or not
  excluded from the CI test loop, or the CI workflow does not run this script.

Standard library only, so it runs on the CI runners without an install step.
"""

import json
import re
import sys
import textwrap
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SKILLS_DIR = ROOT / "skills"
COVERAGE = SKILLS_DIR / "coverage.json"
SRC_DIR = ROOT / "src"
SOLUTION = ROOT / "I-Synergy.Framework.slnx"
CI_WORKFLOW = ROOT / ".github" / "workflows" / "ci.yml"
SCRIPT_NAME = "check-consumer-skills.py"
SKILLS_TESTS_DIR = ROOT / "tests" / "skills"
# Every consumer skill folder carries this prefix so its name cannot collide with a template skill under .ai/skills/.
SKILL_PREFIX = "isynergy-framework-"
SKILL_FILE = "SKILL.md"
AI_SKILLS_DIR = ROOT / ".ai" / "skills"
# The CI test loop skips every project under tests/skills/ with one path pattern (PowerShell regex).
CI_SKILLS_EXCLUSION = "tests[\\\\/]skills"

MARKER = re.compile(r"^<!--\s*example:\s*(\S+?)\s*-->$")
REGION_START = re.compile(r"^\s*#region\s+(\S+)\s*$")
REGION_END = re.compile(r"^\s*#endregion\b")

errors: list[str] = []


def error(path: Path | str, message: str) -> None:
    try:
        shown = Path(path).resolve().relative_to(ROOT).as_posix()
    except (ValueError, OSError):
        shown = str(path)
    errors.append(f"{shown}: {message}")


def read_text(path: Path) -> str:
    return path.read_text(encoding="utf-8-sig").replace("\r\n", "\n").replace("\r", "\n")


def normalize(lines: list[str]) -> str:
    """Trailing whitespace removed, common indentation removed, outer blank lines removed."""
    cleaned = [line.rstrip() for line in lines]
    text = textwrap.dedent("\n".join(cleaned))
    return "\n".join(line.rstrip() for line in text.split("\n")).strip("\n")


def examples_dir(skill: str) -> Path:
    """The skill's main examples project, named after the family without the prefix.
    Head-specific projects are listed by examples_dirs()."""
    family = skill.removeprefix(SKILL_PREFIX)
    pascal = "".join(part.capitalize() for part in family.split("-"))
    return ROOT / "tests" / "skills" / f"ISynergy.Framework.Skills.{pascal}.Examples"


def examples_dirs(skill: str) -> list[Path]:
    """The main examples project plus any head-specific ones, named ISynergy.Framework.Skills.<Pascal>.<Head>.Examples
    (for example the Windows-only heads of the ui skill). Every project is compiled and its regions are checked."""
    main = examples_dir(skill)
    prefix = f"{main.name.rsplit('.Examples', 1)[0]}."
    found = [main] if main.exists() else []
    for path in sorted(SKILLS_TESTS_DIR.iterdir()):
        if path.is_dir() and path != main and path.name.startswith(prefix) and path.name.endswith(".Examples"):
            found.append(path)
    return found


def read_regions(path: Path) -> list[tuple[str, list[str]]]:
    """Returns (region name, body lines) for every #region in the file, in order."""
    found: list[tuple[str, list[str]]] = []
    name, body = None, []
    for line in read_text(path).split("\n"):
        if name is None:
            start = REGION_START.match(line)
            if start:
                name, body = start.group(1), []
            continue
        if REGION_END.match(line):
            found.append((name, body))
            name = None
        else:
            body.append(line)
    if name is not None:
        error(path, f"region '{name}' is not closed by #endregion")
    return found


def load_regions(skill: str) -> dict[str, str]:
    """Returns region name -> normalized content for the skill's examples project."""
    regions: dict[str, str] = {}
    for base in examples_dirs(skill):
        for path in sorted(base.rglob("*.cs")):
            if any(part in ("bin", "obj") for part in path.relative_to(base).parts):
                continue
            for name, body in read_regions(path):
                if name in regions:
                    error(path, f"region '{name}' is defined more than once")
                else:
                    regions[name] = normalize(body)
    return regions


def fenced_blocks(lines: list[str]):
    """Yields (opening line number, language, line above the fence, body, closed) for every code fence.
    The line above is the previous non-blank line outside a fence; an unclosed fence is yielded at the end."""
    previous = ""  # previous non-blank line outside a fence
    in_fence = False
    fence_lang = ""
    block: list[str] = []
    start_line = 0
    for number, line in enumerate(lines, start=1):
        stripped = line.strip()
        if not in_fence:
            if stripped.startswith("```"):
                in_fence = True
                fence_lang = stripped[3:].strip().lower()
                block, start_line = [], number
            elif stripped:
                previous = stripped
        elif stripped == "```":
            in_fence = False
            yield start_line, fence_lang, previous, block, True
            previous = "```"
        else:
            block.append(line)
    if in_fence:
        yield start_line, fence_lang, previous, block, False


def check_frontmatter(path: Path, skill: str, lines: list[str]) -> None:
    # Frontmatter: name must equal the folder, description must be present.
    if not lines or lines[0].strip() != "---" or "---" not in [l.strip() for l in lines[1:]]:
        error(path, "missing frontmatter")
        return
    end = [l.strip() for l in lines[1:]].index("---") + 1
    front = parse_frontmatter(path, lines[1:end])
    if front.get("name") != skill:
        error(path, f"frontmatter name must be '{skill}', found '{front.get('name', '')}'")
    if not front.get("description"):
        error(path, "frontmatter description is empty")
    elif not front["description"].startswith("I-Synergy Framework:"):
        error(path, "frontmatter description must start with 'I-Synergy Framework:'")


def parse_frontmatter(path: Path, lines: list[str]) -> dict[str, str]:
    front = {}
    for line in lines:
        if ":" in line and not line.startswith(" "):
            key, _, value = line.partition(":")
            value = value.strip()
            if value.startswith('"') and value.endswith('"') and len(value) > 1:
                value = value[1:-1]
            elif ": " in value:
                error(path, f"frontmatter '{key.strip()}' contains ': ' and must be in double quotes (invalid YAML)")
            front[key.strip()] = value
    return front


def check_csharp_block(path: Path, skill: str, number: int, previous: str, block: list[str], closed: bool,
                       regions: dict[str, str], used: set[str], seen_markers: set[str]) -> int:
    """Checks one C# block against its marker and region. Returns 1 when the block carries a marker, else 0."""
    marker = MARKER.match(previous)
    if not marker:
        error(path, f"line {number}: C# block has no '<!-- example: NAME -->' marker above it")
        return 0
    name = marker.group(1)
    used.add(name)
    if name in seen_markers:
        error(path, f"line {number}: marker '{name}' is used twice")
    seen_markers.add(name)
    if name not in regions:
        error(path, f"line {number}: no region named '{name}' in the examples projects of skill '{skill}'")
    elif closed and normalize(block) != regions[name]:
        error(path, f"line {number}: block differs from region '{name}'")
    return 1


def check_skill(skill: str, regions: dict[str, str], used: set[str]) -> int:
    path = SKILLS_DIR / skill / SKILL_FILE
    lines = read_text(path).split("\n")
    check_frontmatter(path, skill, lines)

    blocks = 0
    seen_markers: set[str] = set()
    for number, language, previous, block, closed in fenced_blocks(lines):
        if not closed:
            error(path, f"line {number}: code fence is not closed")
        if language == "csharp":
            blocks += check_csharp_block(path, skill, number, previous, block, closed, regions, used, seen_markers)
    return blocks


def check_examples(skill: str) -> None:
    if not examples_dir(skill).exists():
        error(examples_dir(skill), "examples project is missing")
    for base in examples_dirs(skill):
        check_examples_project(base)


def check_examples_project(base: Path) -> None:
    csproj = base / f"{base.name}.csproj"
    if not csproj.exists():
        error(base, "examples project is missing its csproj")
        return
    text = read_text(csproj)
    if "<IsPackable>false</IsPackable>" not in text:
        error(csproj, "examples project must set <IsPackable>false</IsPackable>")
    if "Microsoft.NET.Test.Sdk" in text or "MSTest" in text or "<IsTestProject>true" in text:
        error(csproj, "examples project must not be a test project (CI runs test projects with dotnet test)")
    rel = csproj.relative_to(ROOT).as_posix()
    if rel not in read_text(SOLUTION):
        error(SOLUTION, f"examples project '{rel}' is not in the solution, so CI does not build it")
    ci = read_text(CI_WORKFLOW)
    if base.parent != SKILLS_TESTS_DIR:
        error(base, "examples project must live directly under tests/skills/")
    if CI_SKILLS_EXCLUSION not in ci:
        error(CI_WORKFLOW, "the CI test loop does not exclude tests/skills/ (expected the pattern "
                           f"'{CI_SKILLS_EXCLUSION}')")
    if SCRIPT_NAME not in ci:
        error(CI_WORKFLOW, f"CI does not run {SCRIPT_NAME}")


def check_coverage() -> None:
    if not COVERAGE.exists():
        error(COVERAGE, "coverage.json is missing")
        return
    data = json.loads(read_text(COVERAGE))
    mapping = data.get("libraries")
    if not isinstance(mapping, dict):
        error(COVERAGE, "'libraries' must be an object")
        return

    on_disk = {
        p.name for p in SRC_DIR.iterdir()
        if p.is_dir() and (p / f"{p.name}.csproj").exists()
    }
    for library in sorted(on_disk - set(mapping)):
        error(COVERAGE, f"library '{library}' under src/ has no entry")
    for library in sorted(set(mapping) - on_disk):
        error(COVERAGE, f"entry '{library}' names a library that does not exist under src/")

    skills_in_use: set[str] = set()
    for library, value in sorted(mapping.items()):
        if value == "pending":
            continue
        if not isinstance(value, str) or not (SKILLS_DIR / value / SKILL_FILE).exists():
            error(COVERAGE, f"'{library}' maps to '{value}', which has no skills/{value}/SKILL.md")
            continue
        skills_in_use.add(value)

    for path in sorted(SKILLS_DIR.iterdir()):
        if path.is_dir() and path.name not in skills_in_use:
            error(COVERAGE, f"skill '{path.name}' is not mapped from any library")


def main() -> int:
    check_coverage()

    if not SKILLS_DIR.is_dir():
        error(SKILLS_DIR, "skills/ folder is missing")
        return report(0, 0)

    total_blocks = 0
    total_regions = 0
    for skill_dir in sorted(p for p in SKILLS_DIR.iterdir() if p.is_dir()):
        skill = skill_dir.name
        if not skill.startswith(SKILL_PREFIX):
            error(skill_dir, f"consumer skill folder name must start with '{SKILL_PREFIX}'")
            continue
        if (AI_SKILLS_DIR / skill).is_dir():
            error(skill_dir, f"name collides with the template skill .ai/skills/{skill}")
            continue
        if not (skill_dir / SKILL_FILE).exists():
            error(skill_dir, f"missing {SKILL_FILE}")
            continue
        regions = load_regions(skill)
        used: set[str] = set()
        total_blocks += check_skill(skill, regions, used)
        for name in sorted(set(regions) - used):
            error(SKILLS_DIR / skill / SKILL_FILE, f"region '{name}' is defined in the examples projects but not shown")
        total_regions += len(regions)
        check_examples(skill)

    return report(total_blocks, total_regions)


def report(blocks: int, regions: int) -> int:
    if errors:
        for message in errors:
            print(f"ERROR {message}")
        print(f"FAILED: {len(errors)} problem(s).")
        return 1
    print(f"OK: {blocks} C# block(s) match {regions} region(s); every library is mapped.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
