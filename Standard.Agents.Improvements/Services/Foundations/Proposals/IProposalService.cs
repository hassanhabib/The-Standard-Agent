// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Proposals;

namespace Standard.Agents.Improvements.Services.Foundations.Proposals;

public interface IProposalService
{
    ValueTask<Proposal> RetrieveProposalAsync(ProposalRequest request, CancellationToken cancellationToken);
}
