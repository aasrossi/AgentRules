# AgentRules
<p align="right">Latest Version: 2.5 | Build: 12292026</p>

---

This is a .NET 10 **Model Context Protocol (MCP) server and shared Rules Gate** that keeps AI coding assistants honest, focused, and under your control. Built in C#, it combines strict engineering rules, a live process gate, deterministic file checks, and a bounded Windows terminal into one unified toolset — so AI models cannot hallucinate, go off on wild tangents, or spin in endless repair loops.

## Historical Tidbit

While building real desktop and game-tooling projects in C# — including MultiSteam, WindowX, NitroDock, MapCreator, and ScriptGenie — one problem kept showing up with AI coding assistants. Even smart models love to overthink, guess instead of checking files, make oversized edits, or get stuck trying fix after fix in endless circles.

To stop that, I first built two separate MCP tools (`vseAgentRules` and `vseRulesGate`) to hold AI models to strict chunks, real measurements, and owner approvals. They worked great, so I pulled both apart and rebuilt them from the ground up into one stronger, cleaner master project called **AgentRules** — with a reusable `AgentRules.Gate` library that every future custom MCP can share without copy-pasting code.

<br>

## Screenshots

### MultiSteam UI

<img width="1115" height="628" alt="image" src="https://github.com/user-attachments/assets/9fc5a859-eecb-4fbe-bcd5-b9c64a1afb90" />

<br><br>

---

## Why Use AgentRules?

- **Stops AI models from looping in circles:** A hard 2-fix defect cap and a mandatory `LOOP STOP` force the AI to pause and hand back control instead of burning time on failed fix after failed fix.

- **One failed tool call means stop and ask:** Under the 1-try failed-tool rule, the AI cannot brute-force retries when a command or edit fails.

- **Small, approved chunks only:** Hard diff-size budgets (S3 capped at 3 files / 150 lines; S2 capped at 6 files / 300 lines) keep changes reviewable unless you explicitly approve a larger manifest.

- **No silent skipping of the rules:** The built-in `RulesGate` blocks non-exempt tools until the AI reads the full ruleset (`get_agent_rules`). Whenever you rebuild `AgentRules` or any custom MCP that uses `AgentRules.Gate`, the gate closes again automatically until the rules are read.

- **Every "never" has an "instead":** Instead of vague rules that make AI models stall or improvise, every restriction names the exact fallback action to take.

- **Facts over flattery:** Tool-first grounding, zero-fawn reporting, and a test ratchet ban chain-guessing, empty praise, and weakened or fake-passing tests.

---

## How It Works

AgentRules runs over `stdio` as a local MCP server inside Visual Studio (or any MCP client) and guards both itself and your other custom MCPs:

- **Shared Rules Gate (`AgentRules.Gate`):** When the AI calls `get_agent_rules`, `AgentRules` writes a 4-field stamp (`Pid|StartTicks|StampWrittenUtcTicks|Checkword`) to `%LOCALAPPDATA%\AgentRules\rules_read.stamp`. One read opens all running MCPs that share `AgentRules.Gate`, and rebuilding any of them restarts the process with a newer start time — automatically closing the gate until the rules are read again.

- **12-Rule Core (`AR-2026-01`) + On-Demand Modules:** The core rules stay tight (243 lines) so the AI actually follows them, while deeper guides and templates load on demand through dedicated tools.

- **Visual Progress + Plain-Text Audits:** `PLAN.md`, `PROGRESS.md`, and owner headers use Unicode progress bars, severity circles, and purple-circle checkmark benchmarks for quick human reading, while copyable `END OF HANDOFF` audit blocks stay strict plain ASCII.

- **Visible Bounded Terminal:** Commands run inside a Windows Job Object with a separate watchdog console window showing a live countdown. When time runs out — or if you close the countdown window — the entire process tree is killed cleanly.

---

## How AgentRules Measures Up to DoD and DoT Standards

AgentRules was designed by pulling proven practices from **U.S. Department of Defense (DoD)** software standards (such as MIL-STD configuration control and NASA's Power of 10 safety-critical coding rules) and **U.S. Department of Transportation (DoT)** / aviation safety practices (such as DO-178C traceability and verification), then adapting them specifically for AI coding agents.

### What We Built to Match DoD and DoT Discipline

- **Formal Change Control Before Any Edit:** Just like DoD and DoT Configuration Control Boards, no code or file changes happen until a pre-edit manifest lists exact target files, measured before-sizes, severity level, rules touched, and planned checks — and you give explicit written approval (`yes <chunk>`).

- **Bounded Code Shape and Diff Limits:** Inspired by NASA's Power of 10 rules for flight software, AgentRules enforces small, bounded changes, strict analyzer checks (`EnableNETAnalyzers`, `AnalysisLevel=latest-recommended`, `EnforceCodeStyleInBuild`), and zero-warning / zero-error builds.

- **Independent, Deterministic Verification:** Safety-critical engineering never trusts self-reports. AgentRules adds `measure_files` to verify exact line counts, byte sizes, SHA-256 hashes, BOM, CRLF vs lone LF endings, tabs, trailing spaces, and leftover placeholders directly from disk, paired with a 72-test automated suite.

- **Full Traceability and Append-Only History:** Like DoD/DoT engineering logs, `STATE.md`, `PLAN.md`, `PROGRESS.md`, and `VIOLATIONS.md` keep an append-only record of every chunk, approval, build check, repair count, and failed attempt — nothing gets erased to hide mistakes.

- **Strict Safety Boundaries and Fail-Closed Design:** `RulesGate` fails closed on any doubt (missing, malformed, stale, dead-PID, wrong-checkword, or non-AgentRules process stamps). Destructive actions require explicit confirmation, paths must pass `Path.IsPathFullyQualified`, and `bounded_terminal` isolates every command in a Windows Job Object with a hard deadline.

### Where AgentRules Goes Further for AI — and Where Formal DoD/DoT Still Differs

- **Where AgentRules goes further:** Traditional DoD and DoT standards were written for human teams, not AI models. AgentRules adds AI-specific defenses they never had to solve — a live MCP execution gate, anti-hallucination grounding, a 2-fix loop breaker, a 1-try failed-tool stop, zero-fawn reporting, and a watchdog terminal that stops runaway commands.

- **Honest gap vs. certified DoD/DoT programs:** Formal military and aviation certification still requires independent human peer-review sign-offs, certified test laboratories, formal safety-case audits, and hardware-in-the-loop qualification. Also, because `%LOCALAPPDATA%\AgentRules\rules_read.stamp` is user-writable, `RulesGate` is an engineering workflow guard rather than a security sandbox. Within single-developer and small-team AI-assisted coding, however, AgentRules brings DoD/DoT-grade rigor to every single edit.

---

## Key Features

- **16 Built-In MCP Tools:** Includes `get_agent_rules`, `get_rules_gate_status`, `measure_files`, `log_rule_violation`, `bounded_terminal`, 4 on-demand rule modules (`get_project_docs_module`, `get_compliance_module`, `get_cross_ai_audit_instructions`, `get_maintainer_module`), and 7 ready-to-use templates (`PLAN`, `PROGRESS`, `STATE`, `HANDOFF`, `TESTING_CHECKLIST`, `CHANGE_INSTRUCTION`, `CHANGELOG`).

- **Reusable `AgentRules.Gate` Class Library:** Reference `AgentRules.Gate.csproj` from any future custom MCP server and add `RulesGate.Filter("AR-2026-01")` in `Program.cs` to share the exact same gate behavior.

- **Clear Argument Error Passthrough:** A custom MCP call-tool filter surfaces real `ArgumentException` messages back to the AI client instead of hiding them behind generic SDK errors.

- **Clean Centralized Build Layout:** `Directory.Build.props` sends all outputs to `AgentRules.Build\Debug`, `AgentRules.Build\Release`, and `AgentRules.Build\Publish`, with all intermediate files under `AgentRules.Build\obj\` — leaving zero `bin` or `obj` folders inside `AgentRules`, `AgentRules.Gate`, or `AgentRules.Tests`.

- **72 Automated xUnit Tests:** Standalone test project in `AgentRules.Tests` (kept outside `AgentRules.slnx`) verifying `RulesGate`, core rule text, all tools, terminal validation, and a live stdio MCP server test with 0 warnings and 0 vulnerable packages.

---

## Requirements

- **Operating System:** Windows 10 or Windows 11 (64-bit)

- **SDK / Build Tools:** .NET 10 SDK and Visual Studio 2022 (or newer) with the **.NET desktop development** workload installed

---

## How to Build in Visual Studio

### Step 1: Install Visual Studio and .NET 10

1. Download and install **Visual Studio 2022** (or newer — the free **Community** edition works great) along with the **.NET 10 SDK**.

2. In the **Visual Studio Installer**, make sure **.NET desktop development** is checked.

### Step 2: Open the Project

1. Download this repository (click the green **Code** button on GitHub → **Download ZIP**, then extract it) or clone it with Git.

2. Open the extracted folder and double-click `AgentRules.slnx` (or open Visual Studio and go to **File → Open → Project/Solution** and select `AgentRules.slnx`).

3. Wait a few seconds for Visual Studio to restore NuGet packages (`ModelContextProtocol` and `Microsoft.Extensions.Hosting`).

### Step 3: Build

1. Choose **Debug** or **Release** in the top toolbar.

2. Click **Build → Build Solution** (or press `Ctrl + Shift + B`).

3. Check the **Output** window to confirm `2 succeeded, 0 failed, 0 warnings`.

4. Your built executable is placed cleanly in `AgentRules.Build\Debug\AgentRules.exe` or `AgentRules.Build\Release\AgentRules.exe`, with no `bin` or `obj` folders left inside the project directories.

---

### Optional: Publish a Single-File Executable

1. In **Solution Explorer**, right-click the **AgentRules** project and click **Publish**.

2. Select the included **FolderProfile** and click **Publish**.

3. Visual Studio writes a self-contained single-file `AgentRules.exe` directly into `AgentRules.Build\Publish\`.

---

### Build and Test from the Command Line (Alternative)

Open PowerShell in the repository root and run:

```powershell
dotnet build AgentRules.slnx -c Release
dotnet publish AgentRules\AgentRules.csproj -p:PublishProfile=FolderProfile
```

To run the full 72-test suite:

```powershell
dotnet test AgentRules.Tests\AgentRules.Tests.csproj
```

---

### Registering AgentRules in Visual Studio

Add this entry to your `.mcp.json` file (remember to use double backslashes `\\` in JSON paths):

```json
{
  "servers": {
    "AgentRules": {
      "type": "stdio",
      "command": "C:\\Users\\aasro\\Desktop\\MCP\\AgentRules\\AgentRules.Build\\Publish\\AgentRules.exe",
      "args": []
    }
  }
}
```

A ready-to-copy template is also saved in `AgentRules.MCP\AgentRules.json`, and a starter Copilot instruction file is included in `.github\copilot-instructions.md`.
