// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Proposals;

namespace Standard.Agents.Improvements.Brokers.Proposals;

public sealed class DelegateProposalBroker : IProposalBroker
{
    private readonly Func<ProposalRequest, CancellationToken, ValueTask<Proposal>> propose;

    public DelegateProposalBroker(Func<ProposalRequest, CancellationToken, ValueTask<Proposal>> propose) =>
        this.propose = propose;

    public ValueTask<Proposal> ProposeAsync(ProposalRequest request, CancellationToken cancellationToken) =>
        this.propose(request, cancellationToken);
}
