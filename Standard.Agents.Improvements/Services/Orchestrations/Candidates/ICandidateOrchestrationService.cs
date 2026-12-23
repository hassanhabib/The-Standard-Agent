// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Attempts;
using Standard.Agents.Improvements.Models.Proposals;

namespace Standard.Agents.Improvements.Services.Orchestrations.Candidates;

public interface ICandidateOrchestrationService
{
    ValueTask<Candidate> ProposeCandidateAsync(
        ProposalRequest request,
        string candidateName,
        CancellationToken cancellationToken);
}
