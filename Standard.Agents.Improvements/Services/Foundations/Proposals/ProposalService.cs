// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Brokers.Loggings;
using Standard.Agents.Improvements.Brokers.Proposals;
using Standard.Agents.Improvements.Models.Proposals;

namespace Standard.Agents.Improvements.Services.Foundations.Proposals;

// The improver, as a foundation (SPEC.md §4.16). What it returns is Data: a proposal with no
// prediction, no falsifier or no change is not an experiment, and is refused here before anything
// is built from it.
public partial class ProposalService : IProposalService
{
    private readonly IProposalBroker proposalBroker;
    private readonly ILoggingBroker loggingBroker;

    public ProposalService(IProposalBroker proposalBroker, ILoggingBroker loggingBroker)
    {
        this.proposalBroker = proposalBroker;
        this.loggingBroker = loggingBroker;
    }

    public ValueTask<Proposal> RetrieveProposalAsync(
        ProposalRequest request,
        CancellationToken cancellationToken) =>
        TryCatch(async () =>
        {
            ValidateRequest(request);
            Proposal proposal = await this.proposalBroker.ProposeAsync(request, cancellationToken);
            ValidateProposal(proposal);

            return proposal;
        });
}
