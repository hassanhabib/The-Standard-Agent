// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Proposals;

namespace Standard.Agents.Improvements.Brokers.Proposals;

public interface IProposalBroker
{
    ValueTask<Proposal> ProposeAsync(ProposalRequest request, CancellationToken cancellationToken);
}
