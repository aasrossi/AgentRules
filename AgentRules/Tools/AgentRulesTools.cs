using System.ComponentModel;
using System.Globalization;
using AgentRules.Gate;
using AgentRules.Rules;
using ModelContextProtocol.Server;

namespace AgentRules.Tools;

/// <summary>Rules, gate, module, template and violation-log tools.</summary>
[McpServerToolType]
public static class AgentRulesTools
{
    private const string ViolationsFile = "VIOLATIONS.md";
    private const int RuleCount = 12;

    private static readonly string ViolationsHeader = string.Join(
        Environment.NewLine,
        "# VIOLATIONS",
        "",
        "| Local time | Rule | What happened | Fix applied |",
        "|---|---|---|---|",
        "");

    [McpServerTool(Name = "get_agent_rules")]
    [Description("Returns the full AgentRules rule set and opens the rules gate. Call it first in every chat.")]
    public static string GetAgentRules()
    {
        string? problem = RulesGate.MarkRead(CoreRules.Checkword);
        return problem is null
            ? CoreRules.FullRuleSet
            : $"WARNING: {problem} The gate stays closed, so other AgentRules tools will refuse." +
                $"{Environment.NewLine}{Environment.NewLine}{CoreRules.FullRuleSet}";
    }

    [McpServerTool(Name = "get_rules_gate_status", ReadOnly = true)]
    [Description("Shows whether the rules gate is open and, if closed, why.")]
    public static string GetRulesGateStatus() => RulesGate.Describe(CoreRules.Checkword);

    [McpServerTool(Name = "log_rule_violation", Destructive = false)]
    [Description("Appends one dated row to VIOLATIONS.md in an existing project folder.")]
    public static string LogRuleViolation(
        [Description("Fully qualified path of an existing project folder.")] string projectDirectoryPath,
        [Description("Number of the missed rule, 1 to 12.")] int ruleNumber,
        [Description("What happened.")] string whatHappened,
        [Description("How it was fixed.")] string fixApplied)
    {
        if (string.IsNullOrWhiteSpace(projectDirectoryPath) || !Path.IsPathFullyQualified(projectDirectoryPath))
        {
            throw new ArgumentException(
                @"Pass a fully qualified project folder path instead, for example C:\Work\App.",
                nameof(projectDirectoryPath));
        }

        if (!Directory.Exists(projectDirectoryPath))
        {
            throw new ArgumentException("The project folder does not exist.", nameof(projectDirectoryPath));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(ruleNumber, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(ruleNumber, RuleCount);
        ArgumentException.ThrowIfNullOrWhiteSpace(whatHappened);
        ArgumentException.ThrowIfNullOrWhiteSpace(fixApplied);

        string path = Path.Combine(projectDirectoryPath, ViolationsFile);
        string row = string.Create(
            CultureInfo.InvariantCulture,
            $"| {DateTimeOffset.Now:yyyy-MM-dd HH:mm zzz} | {ruleNumber} | {ToCell(whatHappened)} | {ToCell(fixApplied)} |");
        File.AppendAllText(path, $"{TextBeforeRow(path)}{row}{Environment.NewLine}");
        return $"Logged to {path}{Environment.NewLine}{row}";
    }

    [McpServerTool(Name = "get_project_docs_module", ReadOnly = true)]
    [Description("README, UPDATE, CREDITS and LICENSE formats.")]
    public static string GetProjectDocsModule() => RuleModules.ProjectDocsModule;

    [McpServerTool(Name = "get_compliance_module", ReadOnly = true)]
    [Description("Compliance-style traceability. Load only when asked or for a compliance-sensitive project.")]
    public static string GetComplianceModule() => RuleModules.ComplianceModule;

    [McpServerTool(Name = "get_cross_ai_audit_instructions", ReadOnly = true)]
    [Description("How to build a second-opinion review package. Load only when the owner asks for one.")]
    public static string GetCrossAiAuditInstructions() => RuleModules.CrossAiAuditInstructions;

    [McpServerTool(Name = "get_maintainer_module", ReadOnly = true)]
    [Description("Checks to run when editing these rules.")]
    public static string GetMaintainerModule() => RuleModules.MaintainerModule;

    [McpServerTool(Name = "get_plan_outline_template", ReadOnly = true)]
    [Description("PLAN.md template.")]
    public static string GetPlanOutlineTemplate() => RuleModules.PlanTemplate;

    [McpServerTool(Name = "get_progress_log_template", ReadOnly = true)]
    [Description("PROGRESS.md template.")]
    public static string GetProgressLogTemplate() => RuleModules.ProgressTemplate;

    [McpServerTool(Name = "get_state_template", ReadOnly = true)]
    [Description("STATE.md template.")]
    public static string GetStateTemplate() => RuleModules.StateTemplate;

    [McpServerTool(Name = "get_handoff_template", ReadOnly = true)]
    [Description("Plain ASCII manifest and handoff block.")]
    public static string GetHandoffTemplate() => RuleModules.HandoffTemplate;

    [McpServerTool(Name = "get_testing_checklist_template", ReadOnly = true)]
    [Description("Testing checklist. Load before testing.")]
    public static string GetTestingChecklistTemplate() => RuleModules.TestingChecklistTemplate;

    [McpServerTool(Name = "get_change_instruction_template", ReadOnly = true)]
    [Description("Format for showing code changes in chat.")]
    public static string GetChangeInstructionTemplate() => RuleModules.ChangeInstructionTemplate;

    [McpServerTool(Name = "get_changelog_template", ReadOnly = true)]
    [Description("Changelog entry format.")]
    public static string GetChangelogTemplate() => RuleModules.ChangelogTemplate;

    // Keeps one entry on one table row.
    private static string ToCell(string text) =>
        string.Join(' ', text.Split(['\r', '\n', '|'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private static string TextBeforeRow(string path)
    {
        var file = new FileInfo(path);
        if (!file.Exists || file.Length == 0)
        {
            return ViolationsHeader;
        }

        using FileStream stream = file.OpenRead();
        stream.Seek(-1, SeekOrigin.End);
        return stream.ReadByte() == '\n' ? string.Empty : Environment.NewLine;
    }
}
