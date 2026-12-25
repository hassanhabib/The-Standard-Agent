// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Brokers.Loggings;
using Standard.Agents.Improvements.Models.Attempts;
using Standard.Agents.Improvements.Models.Exceptions;
using Standard.Agents.Improvements.Models.Proposals;
using Standard.Agents.Improvements.Services.Foundations.Codes;
using Standard.Agents.Improvements.Services.Foundations.Proposals;
using Standard.Agents.Improvements.Services.Foundations.Snapshots;
using Xeptions;

namespace Standard.Agents.Improvements.Services.Orchestrations.Candidates;

// Propose, then derive (SPEC.md §4.16 steps 1 and 2): the improver's change becomes a candidate
// only through derivation, which refuses anything frozen.
public partial class CandidateOrchestrationService : ICandidateOrchestrationService
{
    private readonly IProposalService proposalService;
    private readonly ISnapshotService snapshotService;
    private readonly ICodeService codeService;
    private readonly ILoggingBroker loggingBroker;

    public CandidateOrchestrationService(
        IProposalService proposalService,
        ISnapshotService snapshotService,
        ICodeService codeService,
        ILoggingBroker loggingBroker)
    {
        this.proposalService = proposalService;
        this.snapshotService = snapshotService;
        this.codeService = codeService;
        this.loggingBroker = loggingBroker;
    }

    public ValueTask<Candidate> ProposeCandidateAsync(
        ProposalRequest request,
        string candidateName,
        CancellationToken cancellationToken) =>
        TryCatch(async () =>
        {
            if (request is null || string.IsNullOrWhiteSpace(candidateName))
            {
                throw new InvalidCandidateOrchestrationException(
                    message: "A candidate needs a request and a name.");
            }

            Proposal proposal =
                await this.proposalService.RetrieveProposalAsync(request, cancellationToken);

            try
            {
                var version = await this.snapshotService.DeriveVersionAsync(
                    request.Parent,
                    proposal.Change,
                    candidateName,
                    request.MutableEntries);

                // Code that cannot run is refused here, with the compiler's own words, so the next
                // attempt can read them.
                await this.codeService.CompileVersionAsync(version, cancellationToken);

                return new Candidate(proposal, version);
            }
            catch (Xeption refusal) when (refusal is SnapshotValidationException or CodeValidationException)
            {
                // A change derivation refuses is an attempt that ended, not a fault: it keeps the
                // proposal so the log says what was proposed and why it was refused.
                return new Candidate(
                    proposal,
                    Version: null,
                    Refusal: refusal.InnerException?.Message
                        ?? refusal.Message);
            }
        });
}
