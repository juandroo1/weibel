namespace Weibel.Cli;

/// <summary>Exit codes of the CLI (plan.md, section 5).</summary>
public static class ExitCodes
{
    public const int Ok = 0;
    public const int Error = 1;
    public const int AwaitingApproval = 2;
    public const int BudgetExceeded = 3;
}
