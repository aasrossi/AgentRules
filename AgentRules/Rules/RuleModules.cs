namespace AgentRules.Rules;

/// <summary>Modules and templates loaded only when a task needs them.</summary>
public static class RuleModules
{
    public const string ProjectDocsModule = """
        PROJECT DOCUMENTATION MODULE

        New projects get all four files. For an existing project, ask once and record the answer.

        README.md: what the program does and why someone should use it.
        ```
        ## <ProjectName>
        </br>

        ---
        <Plain-language description of what the tool does and why to use it.>

        ---

        ![Alt Text](<image URL, if one exists>)
        ```

        UPDATE.md: the changelog and only the changelog. Newest entry at the very top.
        Never delete a prior entry; add the new one above it instead.
        ```
        ## <YYYY-MM-DD, owner's local date> (<entry number that day>) - <rule or area>: <short title>
        - <change 1>
        - <change 2>
        ```

        CREDITS.md: cumulative. Never remove a contributor unless asked; add new ones instead.
        ```
        ### 🤝 <ProjectName> Credits:
        ---

        - <contributor 1>
        - <contributor 2>
        - <additional credits section, or "none">
        - GitHub Copilot (<model name, if applicable>)
        ```

        LICENSE.md: every new project has one. Never pick a license silently; ask the owner instead.
        """;

    public const string ComplianceModule = """
        COMPLIANCE TRACEABILITY MODULE

        Apply only when the owner asks or the project is flagged compliance-sensitive.

        A. Security control mapping: when a change touches authentication, authorization, data
            storage or transmission, sensitive logging or trust-boundary input validation, record
            the security concern it addresses in PROGRESS.md or SECURITY-CONTROLS.md.
        B. Independent review sign-off: PLAN.md carries Reviewed By / Approved By, PENDING until
            the owner or a named reviewer signs. Never self-approve; wait for them instead.
        C. AUDIT-LOG.md: one entry per change with date and time, what, why, files, build and test
            result and sign-off status. Never edit or delete an entry; append a correction instead.
        D. PLAN.md, PROGRESS.md and AUDIT-LOG.md are never wiped as cleanup; keep them instead.
            Removing or truncating one is a destructive operation (Rule 3).

        Scope honesty: these are lightweight in-repo habits. They are not an ATO, STIG compliance,
        a certified audit trail or an independent security assessment.
        """;

    public const string CrossAiAuditInstructions = """
        CROSS-AI AUDIT MODULE (only when the owner asks)

        Build one self-contained package and show it in chat for the owner to paste elsewhere:
        1. The reviewer instructions below.
        2. PLAN.md and PROGRESS.md in full.
        3. The diff or changed files since the last completed chunk.
        4. The rule numbers claimed as touched and the severity.
        5. The commands and results already shown.
        Do not claim a review happened until the owner returns the findings.

        REVIEWER INSTRUCTIONS
        You are reviewing work done by another AI coding agent under a ruleset called AgentRules.
        Check for:
        1. Scope drift: do the changes match the approved manifest and diff budget?
        2. Unverifiable claims: is every "done" backed by a shown command and result?
        3. Severity: does S1, S2 or S3 match what the diff touches?
        4. S1 handling: was there a hard pause for secrets or destructive operations?
        5. Testing: missing tests, weakened assertions, or a lower pass or higher skip count.
        6. Anything else a careful senior reviewer would flag.
        Report what looks correct, what is uncertain and what is a genuine miss.
        Do not trust the report because it is well formatted.
        """;

    public const string MaintainerModule = """
        RULESET MAINTAINER MODULE (only when editing CoreRules.cs or RuleModules.cs)

        - Change CoreRules.Checkword on every rules edit.
        - Read the whole updated rule text once: contradictions, duplicates and gaps.
        - Check every "Rule N" reference still points to the right rule.
        - Update the matching templates in the same edit.
        - Keep 12 core rules; extend a rule rather than adding a new one without approval.
        - Keep FullRuleSet between 220 and 300 lines.
        - Never write a ban without its way out; put "instead" on the same line.
        - Keep tool names in the rules identical to the server's tool names.
        - Record the change in UPDATE.md and paste the entry into chat.
        - State in chat that the read-through was done and what it found.
        """;

    public const string PlanTemplate = """
        # Plan: <short title>

        ## Status
        Progress: [██████░░░░░░░░░░░░░░] 30% (<done> of <total> chunks DONE-VERIFIED)
        Status: <NOT STARTED, IN PROGRESS, DONE-VERIFIED, FAILED or PAUSED>
        Last updated: <date, time and time zone>
        Checkpoint: <chunk ID and next action>

        ## Objective
        <One or two plain sentences.>

        ## Profile
        - Solution root: <path>
        - Docs folder: <path>
        - Tests folder: <path beside the .sln or .slnx, not in the solution>
        - Target framework: <tfm>

        ## Scope
        - In scope: <items>
        - Out of scope: <items>

        ## Chunk Contracts
        Severity: 🔴 S1 Critical   🟠 S2 High   🟢 S3 Routine
        Benchmark: 🟣✔ estimated against actual time, only when the actual time was measured.
        Progress bar: 20 blocks, one per 5 percent.

        | ID | Status | Severity | Deliverable and files | Diff budget | Verification | Estimate | Actual | Benchmark |
        |---|---|---|---|---|---|---|---|---|
        | <ID> | NOT STARTED | 🟢 S3 - Rules touched: <list> | <files> | <files, lines> | <check, pass criteria> | <minutes> | <minutes or not measured> | 🟣✔ <under, on or over estimate> |

        ## Risks and Open Questions
        - <risk or question, or none>

        ## Approval
        - Written by: <author>
        - Proposed on: <date>
        - Execution approved by, on, scope: <owner, date, chunk IDs, or PENDING>
        - Reviewed By / Approved By (independent review): PENDING

        ## Scope History
        - <superseded chunks and scope changes; keep every entry>
        """;

    public const string ProgressTemplate = """
        # Progress Log: <project>

        ## Current Checkpoint
        Progress: [░░░░░░░░░░░░░░░░░░░░] 0% (0 of <total> chunks DONE-VERIFIED)
        - Last updated: <date, time and time zone>
        - Completed, active, pending, failed, unverified: <chunk IDs>
        - Exact next action: <one action>
        - Owner action required: <no, or the decision needed>

        ## Chunk Status
        Severity: 🔴 S1   🟠 S2   🟢 S3

        | ID | Status | Severity | Estimated | Actual | Benchmark | Evidence | Fix attempts |
        |---|---|---|---|---|---|---|---|
        | <ID> | NOT STARTED | 🟢 S3 - Rules touched: <list> | <minutes> | <minutes or not measured> | 🟣✔ <difference> | <command, exit code, job ID> | 0 |

        ## Baselines (S1 and S2 chunks)
        | File | SHA256 before | Lines and bytes before | Lines and bytes after |
        |---|---|---|---|
        | <path> | <hash> | <lines, bytes> | <lines, bytes> |

        ## Evidence Record (one per chunk or attempt)
        - Chunk and attempt: <ID>
        - Command and working directory: <exact>
        - Job ID, time limit, exit code: <values>
        - Files read back and measured: <paths and results>
        - Not verified: <what and why, or none>

        ## Known-Good Areas
        - <area, what was verified, when>

        ## Append-Only History
        | Time | Chunk | What ran or changed | Result | Next action |
        |---|---|---|---|---|
        | <time> | <ID> | <action> | <pass, fail or unverified> | <next> |
        """;

    public const string StateTemplate = """
        # STATE - <project>

        Read this first. It wins over chat memory. Keep it under 40 lines.

        ## Current chunk
        <ID>: <status>. NEXT: <ID>, waiting for owner yes.

        ## Approved chunk IDs
        <ID> (<date>)

        ## Chunk plan
        - <ID>: <deliverable>

        ## Paths
        - Root: <path>
        - Docs: <folder>
        - Tests: <folder>

        ## Owner decisions
        - <decision>

        ## Exact names
        - <control, member or tool names copied from source>

        ## Measured facts
        - <build, test and file facts>

        ## Open questions
        - <question, or none>
        """;

    public const string HandoffTemplate = """
        CHUNK <id> - <title>   RULES READ: <checkword>

        SUMMARY:
            <2 to 3 plain sentences: what was done and why>
            Severity: <S1, S2 or S3>. Rules touched: <list>.

        FILES:
            <path>: <lines, bytes before> -> <lines, bytes after> (measured)

        CHANGES:
            <path>
                <section or method changed, what changed and why>

        CHECKS:
            <command or check>: <result and exit code>

        NOT VERIFIED:
            <what was not checked and why, or none>

        NOTES:
            <surprises, risks and owner decisions needed>
            Self-critique: weakest point found and addressed: <S1 and S2 only>.

        OWNER WILL SEE:
            <what changes on screen, or nothing on screen and why>

        OWNER TEST:
            1. <step>. Expected: <result>.

        STATUS: <status word>. NEXT: <chunk id>, waiting for owner yes.
        END OF HANDOFF
        """;

    public const string TestingChecklistTemplate = """
        # Testing Checklist: <feature or change>

        ## Code Under Test
        - Files: <paths>
        - Behavior changed or added: <short description>

        ## Test Project
        - <name and folder, or none found and proposing one>

        ## Cases
        | Case | Type | Test name | Result |
        |---|---|---|---|
        | <normal path> | Normal | <test> | <pass or fail> |
        | <empty, null, zero or maximum> | Edge | <test> | <pass or fail> |
        | <invalid input or error> | Failure | <test> | <pass or fail> |

        ## Ratchet
        - Before: <passed, failed, skipped>
        - After: <passed, failed, skipped>

        ## Run Evidence
        - Chunk and attempt: <ID>
        - Command and working directory: <exact>
        - Job ID, time limit, exit code: <values>
        - Build result: <warnings and errors>
        - Failed attempts and fix count: <keep the history>

        ## Needs a Human
        - <look, feel, hardware or outside service, or none>

        ## Outcome
        <Verified, failed or unverified>
        """;

    public const string ChangeInstructionTemplate = """
        FILE: <relative path>
        LINES: <start>-<end>  (check against the current file)
        FOCAL POINT: <short unique anchor near the change>
        PLACEMENT: <ABOVE or BELOW> this existing line:
            <exact existing line>

        CHANGE TYPE: <ADD, MODIFY or DELETE>

        FULL REPLACEMENT CODE (complete method or type, no omissions):
        ```<language>
        <full compilable code>
        ```
        """;

    public const string ChangelogTemplate = """
        # Changelog

        ## [Unreleased]
        ### Added
        - <new files or features>

        ### Changed
        - <file>: <what changed and why>

        ### Fixed
        - <bug fixes>

        ### Removed
        - <deleted files or code>
        """;
}
