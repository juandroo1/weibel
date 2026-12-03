using Weibel.Agents.Research;
using Weibel.Core.Requests;

namespace Weibel.Agents.Author;

/// <summary>
/// Writes or revises the four sections of the briefing for the fact check: the author in the workflow variants, the
/// single agent in <c>single-agent</c> (plan.md, section 1).
/// </summary>
public interface IBriefingWriter
{
    /// <exception cref="Core.Budget.BudgetExceededException">The run's budget is used up.</exception>
    Task<Briefing> WriteAsync(BriefingRequest request, ResearchFindings research, AuthorRevision? revision, CancellationToken cancellationToken);
}
