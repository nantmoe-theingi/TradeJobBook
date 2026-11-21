"""
Writes a Markdown summary of the backend test results for the GitHub Actions job summary.

Reads the .trx files written by `dotnet test --logger trx` and prints a table per test project,
plus the first failed tests with their error messages. Used in .github/workflows/ci.yml:

    python3 .github/scripts/trx_summary.py TestResults >> "$GITHUB_STEP_SUMMARY"

The summary only reports results; whether the job passes is decided by the test step. So this
script never fails: missing, empty, or unreadable result files are reported in the summary, and it
always exits with code 0. Uses only the Python standard library.
"""

import sys
import xml.etree.ElementTree as ET
from pathlib import Path

TRX_NAMESPACE = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
MAX_FAILURES_SHOWN = 20


def project_name(root):
    """The test project's name, e.g. "TradeJobbook.UnitTests", from the test assembly path."""
    method = root.find(".//t:UnitTest/t:TestMethod", TRX_NAMESPACE)
    code_base = method.get("codeBase", "") if method is not None else ""
    return Path(code_base).stem or "Unknown project"


def read_counter(counters, name):
    try:
        return int(counters.get(name, 0)) if counters is not None else 0
    except ValueError:
        return 0


def summarise(trx_file):
    """Counts and failed tests for one .trx file. Raises if the file isn't valid TRX XML."""
    root = ET.parse(trx_file).getroot()
    counters = root.find(".//t:ResultSummary/t:Counters", TRX_NAMESPACE)

    failures = []
    for result in root.findall(".//t:UnitTestResult", TRX_NAMESPACE):
        if result.get("outcome") == "Failed":
            message = result.findtext("t:Output/t:ErrorInfo/t:Message", default="", namespaces=TRX_NAMESPACE).strip()
            first_line = message.splitlines()[0] if message else ""
            failures.append((result.get("testName", "Unknown test"), first_line))

    return {
        "project": project_name(root),
        "total": read_counter(counters, "total"),
        "passed": read_counter(counters, "passed"),
        "failed": read_counter(counters, "failed"),
        "skipped": read_counter(counters, "notExecuted"),
        "failures": failures,
    }


def single_line(text):
    """Keeps list formatting intact when a name or message contains line breaks."""
    return str(text).replace("\r", " ").replace("\n", " ")


def table_cell(text):
    """Keeps table formatting intact: | would otherwise start a new column."""
    return single_line(text).replace("|", "\\|")


def result_label(result):
    if result["failed"] > 0:
        return "❌ Failed"
    if result["total"] == 0:
        return "⚠️ No tests"
    return "✅ Passed"


def write_summary(results_dir, out):
    out.write("## Backend test results\n\n")

    directory = Path(results_dir)
    files = sorted(directory.glob("*.trx")) if directory.is_dir() else []
    if not files:
        out.write("No test results were found. The build may have failed before the tests ran; see the job log.\n")
        return

    results, unreadable = [], []
    for trx_file in files:
        try:
            results.append(summarise(trx_file))
        except (ET.ParseError, OSError, UnicodeDecodeError) as error:
            unreadable.append((trx_file.name, type(error).__name__))

    if results:
        out.write("| Project | Result | Passed | Failed | Skipped | Total |\n")
        out.write("|---|---|---|---|---|---|\n")
        for r in sorted(results, key=lambda r: r["project"]):
            out.write(
                f'| {table_cell(r["project"])} | {result_label(r)} | {r["passed"]} | {r["failed"]} | {r["skipped"]} | {r["total"]} |\n'
            )

    failures = [(r["project"], name, message) for r in results for name, message in r["failures"]]
    if failures:
        out.write(f"\n### Failed tests ({len(failures)})\n\n")
        for project, name, message in failures[:MAX_FAILURES_SHOWN]:
            detail = f": {single_line(message)}" if message else ""
            out.write(f"- **{single_line(project)}** `{single_line(name)}`{detail}\n")
        if len(failures) > MAX_FAILURES_SHOWN:
            out.write(
                f"\n…and {len(failures) - MAX_FAILURES_SHOWN} more. See the job log or the `test-results` artifact.\n"
            )

    if unreadable:
        where = "so they are not included above" if results else "so no results could be shown"
        out.write(f"\n⚠️ Some result files could not be read, {where}. See the job log or the `test-results` artifact:\n\n")
        for name, reason in unreadable:
            out.write(f"- `{single_line(name)}` ({reason})\n")


def main():
    results_dir = sys.argv[1] if len(sys.argv) > 1 else "TestResults"
    try:
        write_summary(results_dir, sys.stdout)
    except Exception as error:  # A summary problem must never fail an otherwise successful workflow.
        sys.stdout.write(f"\n⚠️ The test summary could not be generated ({type(error).__name__}). See the job log.\n")
    return 0


if __name__ == "__main__":
    sys.exit(main())
