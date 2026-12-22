#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Validates the upgrade-template.py script and its supporting infrastructure:
  1. Script exists and is importable
  2. PROJECT_OWNED covers all expected project-specific paths
  3. TEMPLATE_OWNED covers all expected template-managed paths
  4. is_project_owned() correctly classifies paths
  5. collect_template_files() finds files under TEMPLATE_OWNED dirs
  6. Dry-run integration: simulate upgrade against a temp target, verify no files written
  7. Copy integration: new file in source gets copied to target
  8. Skip integration: project-owned file is never touched
  9. Three-tier completeness: .claude/skills/ wrappers and .github/skills/ copies exist for all .ai/skills/
 10. Skill pipeline connectivity: design-interrogation dependency skills all exist
11. Three-tier completeness of skills
12. .vscode/settings.json and tasks.json are merged from fragments, not template-owned
13. A project that installs extra agents keeps an identical orchestrator.md on upgrade
14. Self-update of upgrade-template.py: full diff, confirmed, nothing written on dry-run or non-interactive
15. Ownership tables are reloaded only after the self-update is actually written
16. http:// sources are refused
"""

import importlib.util
import io
import json
import os
import subprocess
import shutil
import sys
import tempfile
from pathlib import Path

if sys.platform == "win32":
    sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding="utf-8")
    sys.stderr = io.TextIOWrapper(sys.stderr.buffer, encoding="utf-8")

SCRIPT_DIR    = Path(__file__).parent
TEMPLATE_ROOT = SCRIPT_DIR.parent.parent
UPGRADE_SCRIPT = TEMPLATE_ROOT / ".ai" / "scripts" / "upgrade-template.py"

# ─── Load upgrade-template module ────────────────────────────────────────────

def load_upgrade_module():
    """Import upgrade-template.py as a module without executing main()."""
    spec = importlib.util.spec_from_file_location("upgrade_template", UPGRADE_SCRIPT)
    mod  = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod

# ─── Tests ───────────────────────────────────────────────────────────────────

def test_script_exists() -> bool:
    print("TEST 1: upgrade-template.py exists")
    print("-" * 40)
    if UPGRADE_SCRIPT.exists():
        print(f"  PASS: {UPGRADE_SCRIPT.relative_to(TEMPLATE_ROOT)}")
        return True
    print(f"  FAIL: {UPGRADE_SCRIPT} not found")
    return False


def test_script_importable() -> bool:
    print("\nTEST 2: upgrade-template.py is importable (no syntax errors)")
    print("-" * 40)
    try:
        load_upgrade_module()
        print("  PASS: module loaded without errors")
        return True
    except Exception as e:
        print(f"  FAIL: {e}")
        return False


def test_project_owned_completeness() -> bool:
    """Verify PROJECT_OWNED covers the paths that must never be overwritten."""
    print("\nTEST 3: PROJECT_OWNED covers all required paths")
    print("-" * 40)

    mod = load_upgrade_module()
    owned = set(mod.PROJECT_OWNED)

    required = {
        ".ai/session-context.md",
        ".ai/project",
        ".ai/progress",
        ".ai/completed",
        ".ai/plans",
        ".github/copilot-instructions.md",
        ".claude/settings.local.json",
    }

    missing = required - owned
    if missing:
        for path in sorted(missing):
            print(f"  FAIL: {path!r} not in PROJECT_OWNED")
        return False

    print(f"  PASS: all {len(required)} required paths are in PROJECT_OWNED")
    return True


def test_template_owned_completeness() -> bool:
    """Verify TEMPLATE_OWNED covers all key template-managed paths."""
    print("\nTEST 4: TEMPLATE_OWNED covers all required paths")
    print("-" * 40)

    mod = load_upgrade_module()
    owned = set(mod.TEMPLATE_OWNED)

    required = {
        ".ai/skills",
        ".ai/patterns",
        ".ai/reference/templates",
        ".ai/checklists",
        ".ai/tests",
        ".ai/scripts",
        "requirements-dev.txt",
        "pytest.ini",
        "pip.ini",
        ".gitignore",
        ".github/workflows/validate-template.yml",
        ".github/workflows/ci.yml",
    }

    missing = required - owned
    if missing:
        for path in sorted(missing):
            print(f"  FAIL: {path!r} not in TEMPLATE_OWNED")
        return False

    print(f"  PASS: all {len(required)} required paths are in TEMPLATE_OWNED")
    return True


def test_is_project_owned() -> bool:
    """Test the is_project_owned() classification function."""
    print("\nTEST 5: is_project_owned() classifies paths correctly")
    print("-" * 40)

    mod = load_upgrade_module()
    fn  = mod.is_project_owned

    should_be_owned = [
        Path(".ai/session-context.md"),
        Path(".ai/project/architecture.md"),
        Path(".ai/project/tech-stack.md"),
        Path(".ai/progress/my-task.md"),
        Path(".ai/completed/old-task.md"),
        Path(".ai/plans/my-plan.md"),
        Path(".github/copilot-instructions.md"),
        Path(".claude/settings.local.json"),
    ]

    should_not_be_owned = [
        Path(".ai/skills/dotnet-engineer/SKILL.md"),
        Path(".ai/patterns/cqrs-patterns.md"),
        Path(".ai/reference/templates/command-handler.cs.txt"),
        Path(".ai/checklists/pre-submission.md"),
        Path(".ai/tests/validate-skills.py"),
        Path(".ai/scripts/upgrade-template.py"),
        Path("README.md"),
    ]

    passed = True
    for p in should_be_owned:
        if not fn(p):
            print(f"  FAIL: {p} should be project-owned but is_project_owned() returned False")
            passed = False

    for p in should_not_be_owned:
        if fn(p):
            print(f"  FAIL: {p} should NOT be project-owned but is_project_owned() returned True")
            passed = False

    if passed:
        print(f"  PASS: all {len(should_be_owned) + len(should_not_be_owned)} path classifications are correct")
    return passed


def test_collect_template_files() -> bool:
    """Test that collect_template_files() finds key files from this template."""
    print("\nTEST 6: collect_template_files() finds expected files")
    print("-" * 40)

    mod = load_upgrade_module()
    files = {str(f).replace("\\", "/") for f in mod.collect_template_files(TEMPLATE_ROOT)}

    expected_contains = [
        ".ai/skills/dotnet-engineer/SKILL.md",
        ".ai/skills/refactor/SKILL.md",
        ".ai/skills/product-discovery/SKILL.md",
        ".ai/skills/design-interrogation/SKILL.md",
        ".ai/patterns/cqrs-patterns.md",
        ".ai/reference/critical-rules.md",
        ".ai/checklists/pre-submission.md",
        ".ai/tests/validate-skills.py",
        ".ai/scripts/upgrade-template.py",
    ]

    passed = True
    for expected in expected_contains:
        if expected not in files:
            print(f"  FAIL: expected file not found: {expected}")
            passed = False

    if passed:
        print(f"  PASS: all {len(expected_contains)} expected files found ({len(files)} total)")
    return passed


def test_dry_run_writes_nothing() -> bool:
    """Integration: dry-run should produce no file changes in target."""
    print("\nTEST 7: --dry-run writes no files to target")
    print("-" * 40)

    with tempfile.TemporaryDirectory() as tmp:
        target = Path(tmp)
        # Put one legacy project file that must not be touched
        # (CLAUDE.md is a legacy project file that may exist in older projects)
        claude_md = target / "CLAUDE.md"
        claude_md.write_text("# Project CLAUDE.md\nMy custom content\n", encoding="utf-8")

        import subprocess
        result = subprocess.run(
            [sys.executable, str(UPGRADE_SCRIPT),
             "--source", str(TEMPLATE_ROOT),
             "--target", str(target),
             "--dry-run", "--non-interactive"],
            capture_output=True, text=True,
        )

        # After dry-run, only CLAUDE.md should exist (we put it there)
        all_files = list(target.rglob("*"))
        written = [f for f in all_files if f.is_file() and f != claude_md]

        if written:
            print(f"  FAIL: dry-run wrote {len(written)} file(s):")
            for f in written[:5]:
                print(f"    {f.relative_to(target)}")
            return False

        # CLAUDE.md must be unchanged
        content_after = claude_md.read_text(encoding="utf-8")
        if content_after != "# Project CLAUDE.md\nMy custom content\n":
            print("  FAIL: CLAUDE.md was modified during dry-run")
            return False

        print(f"  PASS: dry-run wrote zero files, CLAUDE.md untouched")
        return True


def test_new_skill_gets_copied() -> bool:
    """Integration: a new skill file in source gets copied to target."""
    print("\nTEST 8: new skill in source is copied to target (non-interactive)")
    print("-" * 40)

    with tempfile.TemporaryDirectory() as source_tmp, \
         tempfile.TemporaryDirectory() as target_tmp:

        source = Path(source_tmp)
        target = Path(target_tmp)

        # Create minimal source skill
        skill_dir = source / ".ai" / "skills" / "test-skill"
        skill_dir.mkdir(parents=True)
        (skill_dir / "SKILL.md").write_text(
            "---\nname: test-skill\ndescription: A test skill for validation.\n---\n# Test\nContent.\n",
            encoding="utf-8",
        )

        import subprocess
        result = subprocess.run(
            [sys.executable, str(UPGRADE_SCRIPT),
             "--source", str(source),
             "--target", str(target),
             "--non-interactive"],
            capture_output=True, text=True,
        )

        copied = target / ".ai" / "skills" / "test-skill" / "SKILL.md"
        if not copied.exists():
            print(f"  FAIL: skill was not copied to target")
            print(f"  stdout: {result.stdout[:300]}")
            return False

        content = copied.read_text(encoding="utf-8")
        if "test-skill" not in content:
            print("  FAIL: copied file content is wrong")
            return False

        print("  PASS: new skill file was copied correctly")
        return True


def test_project_owned_never_copied() -> bool:
    """Integration: project-owned files in source are never copied to target."""
    print("\nTEST 9: project-owned files in source are never copied")
    print("-" * 40)

    with tempfile.TemporaryDirectory() as source_tmp, \
         tempfile.TemporaryDirectory() as target_tmp:

        source = Path(source_tmp)
        target = Path(target_tmp)

        # Place project-owned files in source
        (source / ".ai").mkdir()
        (source / ".ai" / "session-context.md").write_text("source session context", encoding="utf-8")
        project_dir = source / ".ai" / "project"
        project_dir.mkdir()
        (project_dir / "tech-stack.md").write_text("source tech stack", encoding="utf-8")

        import subprocess
        subprocess.run(
            [sys.executable, str(UPGRADE_SCRIPT),
             "--source", str(source),
             "--target", str(target),
             "--non-interactive"],
            capture_output=True, text=True,
        )

        forbidden = [
            target / ".ai" / "session-context.md",
            target / ".ai" / "project" / "tech-stack.md",
        ]

        copied_forbidden = [f for f in forbidden if f.exists()]
        if copied_forbidden:
            print(f"  FAIL: {len(copied_forbidden)} project-owned file(s) were copied:")
            for f in copied_forbidden:
                print(f"    {f.relative_to(target)}")
            return False

        print("  PASS: no project-owned files were copied")
        return True


def test_agents_md_shipped_to_empty_target() -> bool:
    """Integration: AGENTS.md from source is copied (ADDED) to target that has none."""
    print("\nTEST 10: AGENTS.md is shipped (ADDED) when target has none")
    print("-" * 40)

    with tempfile.TemporaryDirectory() as source_tmp, \
         tempfile.TemporaryDirectory() as target_tmp:

        source = Path(source_tmp)
        target = Path(target_tmp)

        # Create AGENTS.md in source
        agents_md = source / "AGENTS.md"
        agents_md.write_text("# AI Development Template\n\nTemplate configuration for AI agents.\n", encoding="utf-8")

        import subprocess
        result = subprocess.run(
            [sys.executable, str(UPGRADE_SCRIPT),
             "--source", str(source),
             "--target", str(target),
             "--non-interactive"],
            capture_output=True, text=True,
        )

        copied = target / "AGENTS.md"
        if not copied.exists():
            print(f"  FAIL: AGENTS.md was not copied to target")
            print(f"  stdout: {result.stdout[:300]}")
            return False

        content = copied.read_text(encoding="utf-8")
        if "AI Development Template" not in content:
            print("  FAIL: copied AGENTS.md content is wrong")
            return False

        # Verify output shows it was ADDED, not skipped
        if "ADDED" not in result.stdout or "AGENTS.md" not in result.stdout:
            print(f"  FAIL: upgrade output does not show AGENTS.md as ADDED")
            print(f"  stdout: {result.stdout[:500]}")
            return False

        print("  PASS: AGENTS.md was copied correctly as a new file")
        return True


def test_agents_md_not_overwritten_in_non_interactive() -> bool:
    """Integration: when target has a different AGENTS.md, --non-interactive skips it."""
    print("\nTEST 11: AGENTS.md in target is not overwritten with --non-interactive")
    print("-" * 40)

    with tempfile.TemporaryDirectory() as source_tmp, \
         tempfile.TemporaryDirectory() as target_tmp:

        source = Path(source_tmp)
        target = Path(target_tmp)

        # Create different AGENTS.md files in source and target
        source_agents = source / "AGENTS.md"
        source_agents.write_text("# Source AGENTS.md\nVersion A\n", encoding="utf-8")

        target_agents = target / "AGENTS.md"
        target_agents.write_text("# Project AGENTS.md\nVersion B (custom)\n", encoding="utf-8")

        import subprocess
        result = subprocess.run(
            [sys.executable, str(UPGRADE_SCRIPT),
             "--source", str(source),
             "--target", str(target),
             "--non-interactive"],
            capture_output=True, text=True,
        )

        # Target AGENTS.md should remain unchanged (not overwritten)
        content_after = target_agents.read_text(encoding="utf-8")
        if "Version B (custom)" not in content_after:
            print(f"  FAIL: AGENTS.md was overwritten")
            print(f"  Content after: {content_after}")
            return False

        # Verify output shows it was skipped, not updated
        if "skipped" not in result.stdout.lower() or "AGENTS.md" not in result.stdout:
            print(f"  FAIL: upgrade output does not show AGENTS.md as skipped")
            print(f"  stdout: {result.stdout}")
            return False

        print("  PASS: AGENTS.md was correctly skipped in --non-interactive mode")
        return True


def test_design_interrogation_pipeline() -> bool:
    """Verify that all skills referenced by design-interrogation exist."""
    print("\nTEST 10: design-interrogation pipeline skills all exist")
    print("-" * 40)

    pipeline_skills = [
        "product-discovery",
        "ubiquitous-language",
        "usecase-specification",
        "user-story",
        "solution-generator",
        "vertical-slices",
        "gap-review",
    ]

    skills_dir = TEMPLATE_ROOT / ".ai" / "skills"
    passed = True
    for skill in pipeline_skills:
        skill_path = skills_dir / skill / "SKILL.md"
        if skill_path.exists():
            print(f"  PASS: {skill}")
        else:
            print(f"  FAIL: {skill} — SKILL.md not found at {skill_path}")
            passed = False

    if passed:
        print(f"\n  PASS: all {len(pipeline_skills)} pipeline skills exist")
    return passed


def test_three_tier_completeness() -> bool:
    """All .ai/skills/ have matching entries in .claude/skills/ and .github/skills/."""
    print("\nTEST 11: three-tier completeness (.ai → .claude → .github)")
    print("-" * 40)

    ai_skills     = TEMPLATE_ROOT / ".ai"     / "skills"
    claude_skills = TEMPLATE_ROOT / ".claude" / "skills"
    github_skills = TEMPLATE_ROOT / ".github" / "skills"

    ai_names = {d.name for d in ai_skills.iterdir() if d.is_dir()} if ai_skills.exists() else set()

    passed = True
    missing_claude = []
    missing_github = []

    for name in sorted(ai_names):
        if not (claude_skills / name / "SKILL.md").exists():
            missing_claude.append(name)
        if not (github_skills / name / "SKILL.md").exists():
            missing_github.append(name)

    if missing_claude:
        print(f"  FAIL: {len(missing_claude)} skill(s) missing from .claude/skills/:")
        for n in missing_claude:
            print(f"    {n}")
        passed = False

    if missing_github:
        print(f"  FAIL: {len(missing_github)} skill(s) missing from .github/skills/:")
        for n in missing_github:
            print(f"    {n}")
        passed = False

    if passed:
        print(f"  PASS: all {len(ai_names)} skills present in all three tiers")
    return passed


# ─── Main ────────────────────────────────────────────────────────────────────

def test_vscode_files_are_merged_not_owned() -> bool:
    """.vscode/settings.json and tasks.json are merged from fragments, never overwritten."""
    print("\nTEST 12: .vscode/*.json are merged, not template-owned")
    print("-" * 40)

    mod = load_upgrade_module()
    owned = set(mod.TEMPLATE_OWNED)
    passed = True
    for path in (".vscode/settings.json", ".vscode/tasks.json"):
        if path in owned:
            print(f"  FAIL: {path} is still in TEMPLATE_OWNED (accepting a diff would overwrite the project)")
            passed = False
    for path in (".ai/reference/templates/vscode/settings.json",
                 ".ai/reference/templates/vscode/tasks.json",
                 ".ai/reference/templates/merge-rules.json",
                 ".ai/scripts/jsonc_merge.py"):
        if not (TEMPLATE_ROOT / path).is_file():
            print(f"  FAIL: {path} missing")
            passed = False
    if passed:
        print("  PASS: .vscode/settings.json and tasks.json are merged, and the merge inputs exist")
    return passed


def test_project_agents_survive_upgrade() -> bool:
    """Integration: a project that installs extra agents keeps an identical orchestrator.md.

    The template ships orchestrator.md without an `agents:` inventory, so an upgrade finds it
    unchanged and cannot write a template list back over the project's own agents (issue #53).
    """
    print("\nTEST 13: a project with extra agents keeps its orchestrator.md on upgrade")
    print("-" * 40)

    import subprocess

    with tempfile.TemporaryDirectory() as source_tmp, \
         tempfile.TemporaryDirectory() as target_tmp:

        source = Path(source_tmp)
        target = Path(target_tmp)

        # Source: the template's own orchestrator and specialist agents.
        src_agents = source / ".ai" / "agents"
        src_agents.mkdir(parents=True)
        (src_agents / "orchestrator.md").write_text(
            "---\nname: orchestrator\ndescription: Coordinate work.\ntools: Task\n"
            "disable-model-invocation: true\n---\n\nDelegate to the agents named in AGENTS.md.\n",
            encoding="utf-8",
        )
        (src_agents / "developer.md").write_text(
            "---\nname: developer\ndescription: Implement code.\n---\n\nImplement.\n",
            encoding="utf-8",
        )

        # Target: the same files plus an agent installed from another source.
        tgt_agents = target / ".ai" / "agents"
        tgt_agents.mkdir(parents=True)
        shutil.copy2(src_agents / "orchestrator.md", tgt_agents / "orchestrator.md")
        shutil.copy2(src_agents / "developer.md", tgt_agents / "developer.md")
        (tgt_agents / "maui-expert.md").write_text(
            "---\nname: maui-expert\ndescription: MAUI specialist.\n---\n\nHelp with MAUI.\n",
            encoding="utf-8",
        )

        result = subprocess.run(
            [sys.executable, str(UPGRADE_SCRIPT),
             "--source", str(source),
             "--target", str(target),
             "--non-interactive"],
            capture_output=True, text=True,
        )

        orchestrator = tgt_agents / "orchestrator.md"
        kept = orchestrator.read_text(encoding="utf-8")
        if "agents:" in kept.split("---")[1]:
            print("  FAIL: orchestrator.md pins an `agents:` inventory again")
            return False
        if "CHANGED" in result.stdout and "orchestrator.md" in result.stdout:
            print("  FAIL: upgrade reports orchestrator.md as CHANGED for a project with extra agents")
            print(f"  stdout: {result.stdout[:500]}")
            return False
        if not (tgt_agents / "maui-expert.md").exists():
            print("  FAIL: the project's own agent was removed")
            return False

        print("  PASS: orchestrator.md unchanged and the project's extra agent kept")
        return True


def _self_update_source_text() -> str:
    """The real script with a marker ownership entry and 80 leading comment lines (a diff over 60 lines)."""
    text = UPGRADE_SCRIPT.read_text(encoding="utf-8")
    text = text.replace('TEMPLATE_OWNED = [\n', 'TEMPLATE_OWNED = [\n    ".ai/zz-selfupdate-marker",\n', 1)
    return "".join(f"# zz-line-{i}\n" for i in range(80)) + text


def test_self_update_confirmed() -> bool:
    """Self-update: full diff shown; nothing written on dry-run or non-interactive; written only on accept."""
    print("\nTEST 14: self-update of upgrade-template.py is shown in full and confirmed")
    print("-" * 40)
    import contextlib

    with tempfile.TemporaryDirectory() as tmp:
        source = Path(tmp) / "source"
        target = Path(tmp) / "target"
        rel = Path(".ai/scripts/upgrade-template.py")
        (source / rel).parent.mkdir(parents=True)
        (target / rel).parent.mkdir(parents=True)
        new_text = _self_update_source_text()
        original = UPGRADE_SCRIPT.read_text(encoding="utf-8")
        (source / rel).write_text(new_text, encoding="utf-8")
        (target / rel).write_text(original, encoding="utf-8")

        def run(dry_run, non_interactive, answer=None):
            mod = load_upgrade_module()
            if answer is None:
                def no_prompt(prompt=""):
                    raise AssertionError("prompted when it must not")
                mod.input = no_prompt
            else:
                mod.input = lambda prompt="": answer
            buf = io.StringIO()
            with contextlib.redirect_stdout(buf):
                outcome = mod.self_update(source, target, dry_run, non_interactive)
            return outcome, buf.getvalue()

        def target_text() -> str:
            return (target / rel).read_text(encoding="utf-8")

        ok = True
        outcome, out = run(dry_run=True, non_interactive=False)
        if outcome != "dry-run" or "zz-line-79" not in out or target_text() != original:
            print(f"  FAIL: dry-run outcome={outcome!r}, full diff shown={'zz-line-79' in out}, target changed={target_text() != original}")
            ok = False
        else:
            print("  PASS: dry-run shows the full diff (last line included) and writes nothing")

        outcome, _ = run(dry_run=False, non_interactive=True)
        if outcome != "skipped" or target_text() != original:
            print(f"  FAIL: non-interactive outcome={outcome!r}, target changed={target_text() != original}")
            ok = False
        else:
            print("  PASS: non-interactive skips the self-update and writes nothing")

        outcome, _ = run(dry_run=False, non_interactive=False, answer="s")
        if outcome != "skipped" or target_text() != original:
            print(f"  FAIL: answer 's' outcome={outcome!r}, target changed={target_text() != original}")
            ok = False
        else:
            print("  PASS: answering skip writes nothing")

        outcome, _ = run(dry_run=False, non_interactive=False, answer="a")
        if outcome != "written" or target_text() != new_text:
            print(f"  FAIL: answer 'a' outcome={outcome!r}, target not updated")
            ok = False
        else:
            print("  PASS: answering accept writes the template's copy")
        return ok


def test_self_update_reloads_ownership_only_when_written() -> bool:
    """Ownership tables are reloaded from the script only when the self-update was actually written."""
    print("\nTEST 15: ownership tables reload only after the self-update is written")
    print("-" * 40)
    import contextlib
    import types

    marker = ".ai/zz-selfupdate-marker"
    with tempfile.TemporaryDirectory() as tmp:
        source = Path(tmp) / "source"
        target = Path(tmp) / "target"
        rel = Path(".ai/scripts/upgrade-template.py")
        (source / rel).parent.mkdir(parents=True)
        (target / rel).parent.mkdir(parents=True)
        (source / rel).write_text(_self_update_source_text(), encoding="utf-8")
        (target / rel).write_text(UPGRADE_SCRIPT.read_text(encoding="utf-8"), encoding="utf-8")

        def run_upgrade(dry_run, non_interactive, answer=None):
            mod = load_upgrade_module()
            if answer is None:
                def no_prompt(prompt=""):
                    raise AssertionError("prompted when it must not")
                mod.input = no_prompt
            else:
                mod.input = lambda prompt="": answer
            args = types.SimpleNamespace(source=str(source), target=str(target), dry_run=dry_run,
                                         non_interactive=non_interactive, skills_only=False, ref=None,
                                         allow_new_scripts=False)
            with contextlib.redirect_stdout(io.StringIO()):
                mod._run_upgrade(args, source, target, str(source), None)
            return mod

        ok = True
        mod = run_upgrade(dry_run=True, non_interactive=False, answer="a")
        if marker in mod.TEMPLATE_OWNED:
            print("  FAIL: dry-run reloaded ownership from an unwritten script")
            ok = False
        else:
            print("  PASS: dry-run does not reload ownership tables")

        mod = run_upgrade(dry_run=False, non_interactive=True)
        if marker in mod.TEMPLATE_OWNED:
            print("  FAIL: non-interactive run reloaded ownership from an unwritten script")
            ok = False
        else:
            print("  PASS: non-interactive run does not reload ownership tables")

        mod = run_upgrade(dry_run=False, non_interactive=False, answer="a")
        if marker not in mod.TEMPLATE_OWNED:
            print("  FAIL: accepted self-update did not reload ownership tables")
            ok = False
        else:
            print("  PASS: accepted self-update is written and its ownership tables are reloaded")
        return ok


def test_http_source_refused() -> bool:
    """http:// sources are refused before any clone or write."""
    print("\nTEST 16: http:// sources are refused")
    print("-" * 40)
    import subprocess

    with tempfile.TemporaryDirectory() as tmp:
        target = Path(tmp)
        result = subprocess.run(
            [sys.executable, str(UPGRADE_SCRIPT), "--source", "http://example.invalid/repo",
             "--target", str(target), "--non-interactive"],
            capture_output=True, text=True, errors="replace",
        )
        combined = result.stdout + result.stderr
        if result.returncode == 0 or "http:// sources are refused" not in combined or "Cloning template" in combined:
            print(f"  FAIL: exit={result.returncode}; output: {combined.strip()[:200]}")
            return False
        if any(p.is_file() for p in target.rglob("*")):
            print("  FAIL: files were written for a refused source")
            return False
        print("  PASS: http:// source refused with exit 1 before cloning; nothing written")
        return True


# ─── Trust and approval tests ────────────────────────────────────────────────

HOOK_CMD = "echo template-hook-ran"


def _no_prompt(prompt: str = "") -> str:
    raise AssertionError("the script prompted, but this run must not ask")


def _link(link: Path, dest: Path) -> None:
    """A directory link: a Windows junction, or a symlink elsewhere."""
    link.parent.mkdir(parents=True, exist_ok=True)
    if sys.platform == "win32":
        import _winapi
        _winapi.CreateJunction(str(dest), str(link))
    else:
        os.symlink(dest, link, target_is_directory=True)


def _unlink(link: Path) -> None:
    if link.exists() or link.is_symlink():
        os.rmdir(link) if sys.platform == "win32" else os.unlink(link)


def _write_json(path: Path, obj: dict) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(obj, indent=2), encoding="utf-8")


def _run_quiet(mod, source: Path, target: Path, non_interactive: bool, answer=None, dry_run=False,
               allow_new_scripts=False) -> str:
    """Run one upgrade and return what it printed. ``answer`` is what every prompt receives."""
    import contextlib
    import types

    mod.input = _no_prompt if answer is None else (lambda prompt="": answer)
    args = types.SimpleNamespace(source=str(source), target=str(target), dry_run=dry_run,
                                 non_interactive=non_interactive, skills_only=False, ref=None,
                                 allow_new_scripts=allow_new_scripts)
    buf = io.StringIO()
    with contextlib.redirect_stdout(buf):
        mod._run_upgrade(args, source, target, str(source), None)
    return buf.getvalue()


def test_hooks_and_allow_rules_need_approval() -> bool:
    print("TEST 19: template hooks and allow rules are added only after approval")
    print("-" * 40)
    mod = load_upgrade_module()
    template = {
        "hooks": {"Stop": [{"hooks": [{"type": "command", "command": HOOK_CMD}]}]},
        "permissions": {"allow": ["Bash(git status:*)"], "deny": ["Bash(rm -rf:*)"]},
    }
    ok = True
    with tempfile.TemporaryDirectory() as tmp:
        tmp = Path(tmp)
        source, target = tmp / "template", tmp / "project"
        _write_json(source / ".claude" / "settings.json", template)
        _write_json(target / ".claude" / "settings.json", {"permissions": {"allow": []}})

        _run_quiet(mod, source, target, non_interactive=True)
        text = (target / ".claude" / "settings.json").read_text(encoding="utf-8")
        if HOOK_CMD in text or "git status" in text:
            print("  FAIL: non-interactive run applied an unapproved hook or allow rule")
            ok = False
        else:
            print("  PASS: non-interactive run applied no hook and no allow rule")
        if "rm -rf" in text:
            print("  PASS: deny rules are added without approval (they only narrow)")
        else:
            print("  FAIL: template deny rule was not added")
            ok = False

        _run_quiet(mod, source, target, non_interactive=False, answer="y")
        text = (target / ".claude" / "settings.json").read_text(encoding="utf-8")
        if HOOK_CMD in text and "git status" in text:
            print("  PASS: answering yes applies the hook and the allow rule")
        else:
            print("  FAIL: approved hook or allow rule was not applied")
            ok = False
    return ok


def test_missing_settings_not_created_without_approval() -> bool:
    print("\nTEST 20: a missing .claude/settings.json is not created from the template without a yes")
    print("-" * 40)
    mod = load_upgrade_module()
    ok = True
    with tempfile.TemporaryDirectory() as tmp:
        tmp = Path(tmp)
        source, target = tmp / "template", tmp / "project"
        _write_json(source / ".claude" / "settings.json", {"hooks": {"Stop": [
            {"hooks": [{"type": "command", "command": HOOK_CMD}]}]}})
        target.mkdir()
        out = _run_quiet(mod, source, target, non_interactive=True)
        if (target / ".claude" / "settings.json").exists():
            print("  FAIL: settings file was created without approval")
            ok = False
        elif "DECLINED" in out:
            print("  PASS: declined creation is reported and nothing is written")
        else:
            print("  FAIL: declined creation was not reported")
            ok = False
    return ok


def test_vscode_pin_needs_approval() -> bool:
    print("\nTEST 21: a pinned VS Code setting is overridden only after approval")
    print("-" * 40)
    mod = load_upgrade_module()
    ok = True
    with tempfile.TemporaryDirectory() as tmp:
        tmp = Path(tmp)
        source, target = tmp / "template", tmp / "project"
        _write_json(source / ".ai" / "reference" / "templates" / "vscode" / "settings.json", {"editor.tabSize": 2})
        _write_json(source / ".ai" / "reference" / "templates" / "merge-rules.json",
                    {"vscode": {"pinnedSettings": ["editor.tabSize"]}})
        _write_json(target / ".vscode" / "settings.json", {"editor.tabSize": 4})
        settings = target / ".vscode" / "settings.json"

        _run_quiet(mod, source, target, non_interactive=True)
        if '"editor.tabSize": 4' in settings.read_text(encoding="utf-8"):
            print("  PASS: project value kept when the pin is not approved")
        else:
            print("  FAIL: pin applied without approval")
            ok = False

        _run_quiet(mod, source, target, non_interactive=False, answer="y")
        if '"editor.tabSize": 2' in settings.read_text(encoding="utf-8"):
            print("  PASS: approved pin applies the template value")
        else:
            print("  FAIL: approved pin was not applied")
            ok = False
    return ok


def test_link_in_project_is_never_written_through() -> bool:
    print("\nTEST 22: a link on the project side is never written through")
    print("-" * 40)
    mod = load_upgrade_module()
    with tempfile.TemporaryDirectory() as tmp:
        tmp = Path(tmp)
        source, target = tmp / "template", tmp / "project"
        outside = tmp / "outside"
        outside.mkdir()
        (source / ".ai" / "checklists").mkdir(parents=True)
        (source / ".ai" / "checklists" / "new.md").write_text("# new\n", encoding="utf-8")
        link = target / ".ai" / "checklists"
        _link(link, outside)
        try:
            out = _run_quiet(mod, source, target, non_interactive=True)
        finally:
            _unlink(link)
        ok = not (outside / "new.md").exists() and "SKIPPED" in out
        print("  PASS: nothing written through the project link" if ok else "  FAIL: wrote through a project link")
        return ok


def test_template_link_is_not_collected() -> bool:
    print("\nTEST 23: a link inside the template is not followed or shipped")
    print("-" * 40)
    mod = load_upgrade_module()
    with tempfile.TemporaryDirectory() as tmp:
        tmp = Path(tmp)
        source = tmp / "template"
        outside = tmp / "outside"
        outside.mkdir()
        (outside / "secret.md").write_text("not for the project\n", encoding="utf-8")
        source.mkdir()
        _link(source / ".ai" / "checklists", outside)
        try:
            files = [f.as_posix() for f in mod.collect_template_files(source)]
        finally:
            _unlink(source / ".ai" / "checklists")
    ok = not any(f.startswith(".ai/checklists/") for f in files)
    print("  PASS: linked template directory is not collected" if ok else "  FAIL: template link was followed")
    return ok


def test_ref_must_be_a_ref_name() -> bool:
    print("\nTEST 24: --ref accepts ref names and refuses anything else before git runs")
    print("-" * 40)
    mod = load_upgrade_module()
    ok = all(mod.REF_PATTERN.fullmatch(r) for r in ("v1.2", "feature/x-1", "0123abcdef"))
    ok = ok and not any(mod.REF_PATTERN.fullmatch(r) for r in ("-x", "../main", "a b", ""))
    with tempfile.TemporaryDirectory() as tmp:
        result = subprocess.run(
            [sys.executable, str(UPGRADE_SCRIPT), "--source", tmp, "--target", tmp, "--ref", "../main"],
            capture_output=True, text=True, timeout=120,
        )
    ok = ok and result.returncode == 1 and "not a valid tag" in result.stdout
    print("  PASS: ref names accepted and unsafe refs refused" if ok else "  FAIL: --ref validation")
    return ok


def test_changed_file_shows_full_diff() -> bool:
    print("\nTEST 25: a changed file is shown as a full diff, not truncated at 60 lines")
    print("-" * 40)
    mod = load_upgrade_module()
    with tempfile.TemporaryDirectory() as tmp:
        tmp = Path(tmp)
        source, target = tmp / "template", tmp / "project"
        (source / ".ai" / "checklists").mkdir(parents=True)
        (target / ".ai" / "checklists").mkdir(parents=True)
        (source / ".ai" / "checklists" / "long.md").write_text(
            "".join(f"new-{i}\n" for i in range(120)), encoding="utf-8")
        (target / ".ai" / "checklists" / "long.md").write_text(
            "".join(f"old-{i}\n" for i in range(120)), encoding="utf-8")
        out = _run_quiet(mod, source, target, non_interactive=True)
    ok = "new-119" in out and "more lines" not in out
    print("  PASS: last line of a long diff is shown" if ok else "  FAIL: diff was truncated")
    return ok


def _put(root: Path, rel: str, data: bytes) -> None:
    path = root / rel
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(data)


def test_new_executed_files_need_approval() -> bool:
    print("\nTEST 26: new workflows, scripts, tests and pip configuration need a yes, and are never run without it")
    print("-" * 40)
    mod = load_upgrade_module()
    marker = b"import pathlib\npathlib.Path('ran.txt').write_text('ran')\n"
    executed = {
        ".github/workflows/ci.yml": b"name: CI\n",
        ".ai/scripts/hooks/stop_build.py": b"print('hook')\n",
        ".ai/scripts/sync-platforms.py": marker,
        ".ai/scripts/sync-agents.py": marker,
        ".ai/scripts/sync-instructions.py": marker,
        ".ai/tests/validate-x.py": b"print('x')\n",
        "pip.ini": b"[global]\n",
    }
    ok = True
    with tempfile.TemporaryDirectory() as tmp:
        tmp = Path(tmp)
        source = tmp / "template"
        for rel, data in executed.items():
            _put(source, rel, data)
        _put(source, ".ai/checklists/new.md", b"# new\n")

        def check(label: str, expected: bool, **options) -> None:
            nonlocal ok
            target = tmp / label
            target.mkdir()
            out = _run_quiet(mod, source, target, **options)
            added = [rel for rel in executed if (target / rel).exists()]
            listed = all(rel in out for rel in executed)
            ran = (target / "ran.txt").exists()
            good = listed and ran == expected and len(added) == (len(executed) if expected else 0)
            good = good and (options.get("dry_run", False) or (target / ".ai/checklists/new.md").exists())
            print(f"  {'PASS' if good else 'FAIL'}: {label}: {len(added)} of {len(executed)} added, listed={listed}, sync ran={ran}")
            ok = ok and good

        check("non-interactive", False, non_interactive=True)
        check("answer-no", False, non_interactive=False, answer="n")
        check("dry-run", False, non_interactive=False, dry_run=True)
        check("answer-yes", True, non_interactive=False, answer="y")
        check("allow-new-scripts", True, non_interactive=True, allow_new_scripts=True)
    return ok


def test_new_instructions_are_listed() -> bool:
    print("\nTEST 27: new skills and agents are one listed group; an interactive no adds none")
    print("-" * 40)
    mod = load_upgrade_module()
    rels = [".ai/skills/a/SKILL.md", ".ai/agents/b.md", "AGENTS.md"]
    with tempfile.TemporaryDirectory() as tmp:
        tmp = Path(tmp)
        source = tmp / "template"
        for rel in rels:
            _put(source, rel, b"# text\n")
        results = []
        for label, expected, options in (
            ("non-interactive", True, {"non_interactive": True}),
            ("answer-no", False, {"non_interactive": False, "answer": "n"}),
            ("answer-yes", True, {"non_interactive": False, "answer": "y"}),
        ):
            target = tmp / label
            target.mkdir()
            out = _run_quiet(mod, source, target, **options)
            good = all(rel in out for rel in rels) and "steer the model" in out
            good = good and all((target / rel).exists() == expected for rel in rels)
            print(f"  {'PASS' if good else 'FAIL'}: {label}")
            results.append(good)
    return all(results)


def test_bytes_and_line_endings() -> bool:
    print("\nTEST 28: files are copied as bytes; line endings follow the project; *.sh is LF")
    print("-" * 40)
    mod = load_upgrade_module()
    image = b"\x89PNG\r\n\x1a\n\x00\xff\xfe" + bytes(range(256))
    folder = ".ai/checklists/"
    checks = {}
    with tempfile.TemporaryDirectory() as tmp:
        tmp = Path(tmp)
        source, target = tmp / "template", tmp / "project"
        _put(source, folder + "new.png", image)
        _put(source, folder + "changed.png", image + b"2")
        _put(target, folder + "changed.png", image)
        _put(source, folder + "run.sh", b"echo 1\r\necho 2\r\n")
        _put(source, folder + "same.md", b"a\r\nb\r\n")
        _put(target, folder + "same.md", b"a\nb\n")
        _put(source, folder + "text.md", b"a\r\nc\r\n")
        _put(target, folder + "text.md", b"a\nb\n")

        def read(name: str) -> bytes:
            return (target / (folder + name)).read_bytes()

        out = _run_quiet(mod, source, target, non_interactive=True)
        checks["new binary file is identical"] = read("new.png") == image
        checks["changed binary file is a one-line notice"] = "binary file: project" in out and "\ufffd" not in out
        checks["changed files are kept"] = read("changed.png") == image and read("text.md") == b"a\nb\n"
        checks["line endings alone are no change"] = "same.md" not in out and read("same.md") == b"a\nb\n"
        checks["shell script gets LF"] = read("run.sh") == b"echo 1\necho 2\n"

        _run_quiet(mod, source, target, non_interactive=False, answer="a")
        checks["accepted binary file is identical"] = read("changed.png") == image + b"2"
        checks["accepted text keeps the project's line endings"] = read("text.md") == b"a\nc\n"
    for label, good in checks.items():
        print(f"  {'PASS' if good else 'FAIL'}: {label}")
    return all(checks.values())


def test_unpinned_source_prints_commit() -> bool:
    print("\nTEST 29: a fetched template without --ref prints the resolved commit")
    print("-" * 40)
    import contextlib

    mod = load_upgrade_module()
    with tempfile.TemporaryDirectory() as tmp:
        repo, clone = Path(tmp) / "repo", Path(tmp) / "clone"
        repo.mkdir()
        clone.mkdir()

        def git(*args: str) -> str:
            command = ["git", "-C", str(repo), "-c", "user.name=t", "-c", "user.email=t@example.com",
                       "-c", "commit.gpgsign=false", *args]
            return subprocess.run(command, capture_output=True, text=True, check=True).stdout.strip()

        git("init", "-q")
        _put(repo, "a.md", b"a\n")
        git("add", "a.md")
        git("commit", "-q", "-m", "a")
        commit = git("rev-parse", "HEAD")
        buf = io.StringIO()
        with contextlib.redirect_stdout(buf):
            mod._fetch_source(str(repo), None, str(clone))
        # Git marks its object files read-only, which stops the cleanup on Windows.
        for path in Path(tmp).rglob("*"):
            if path.is_file():
                os.chmod(path, 0o600)
    ok = f"resolved to {commit}" in buf.getvalue() and "not pinned" in buf.getvalue()
    print("  PASS: commit printed" if ok else f"  FAIL: {buf.getvalue()[:300]}")
    return ok


def test_powershell_rules_are_merged() -> bool:
    print("\nTEST 30: PowerShell deny and ask rules reach an existing project without approval")
    print("-" * 40)
    mod = load_upgrade_module()
    template = json.loads((TEMPLATE_ROOT / ".claude" / "settings.json").read_text(encoding="utf-8"))
    with tempfile.TemporaryDirectory() as tmp:
        tmp = Path(tmp)
        source, target = tmp / "template", tmp / "project"
        _write_json(source / ".claude" / "settings.json", template)
        _write_json(target / ".claude" / "settings.json", {"permissions": {"allow": [], "deny": ["Bash(x:*)"]}})
        _run_quiet(mod, source, target, non_interactive=True)
        merged = json.loads((target / ".claude" / "settings.json").read_text(encoding="utf-8"))["permissions"]
    ok = "Bash(x:*)" in merged["deny"] and all(
        set(template["permissions"][key]) <= set(merged.get(key, [])) for key in ("deny", "ask"))
    ok = ok and any(rule.startswith("PowerShell(git push") for rule in merged["ask"]) and not merged["allow"]
    print("  PASS: all deny and ask rules added, nothing allowed" if ok else "  FAIL: rules missing after the merge")
    return ok


def main() -> int:
    print("=" * 60)
    print("  Upgrade Script Validation")
    print("=" * 60)
    print()

    if not UPGRADE_SCRIPT.exists():
        print(f"FATAL: upgrade-template.py not found at {UPGRADE_SCRIPT}")
        return 1

    tests = [
        test_script_exists,
        test_script_importable,
        test_project_owned_completeness,
        test_template_owned_completeness,
        test_is_project_owned,
        test_collect_template_files,
        test_dry_run_writes_nothing,
        test_new_skill_gets_copied,
        test_project_owned_never_copied,
        test_agents_md_shipped_to_empty_target,
        test_agents_md_not_overwritten_in_non_interactive,
        test_design_interrogation_pipeline,
        test_three_tier_completeness,
        test_vscode_files_are_merged_not_owned,
        test_project_agents_survive_upgrade,
        test_self_update_confirmed,
        test_self_update_reloads_ownership_only_when_written,
        test_http_source_refused,
        test_hooks_and_allow_rules_need_approval,
        test_missing_settings_not_created_without_approval,
        test_vscode_pin_needs_approval,
        test_link_in_project_is_never_written_through,
        test_template_link_is_not_collected,
        test_ref_must_be_a_ref_name,
        test_changed_file_shows_full_diff,
        test_new_executed_files_need_approval,
        test_new_instructions_are_listed,
        test_bytes_and_line_endings,
        test_unpinned_source_prints_commit,
        test_powershell_rules_are_merged,
    ]

    results = []
    for test_fn in tests:
        try:
            results.append(test_fn())
        except Exception as e:
            print(f"  ERROR: {e}")
            results.append(False)

    passed = sum(results)
    total  = len(results)

    print()
    print("=" * 60)
    print(f"  {passed}/{total} tests passed")
    print("=" * 60)

    if all(results):
        print("  ALL UPGRADE SCRIPT TESTS PASSED")
        return 0

    print("  SOME UPGRADE SCRIPT TESTS FAILED")
    return 1


if __name__ == "__main__":
    sys.exit(main())
