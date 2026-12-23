// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Exceptions;
using Standard.Agents.Improvements.Models.Proposals;

namespace Standard.Agents.Improvements.Services.Foundations.Proposals;

public partial class ProposalService
{
    private static void ValidateRequest(ProposalRequest request)
    {
        if (request is null || request.Parent is null || request.Improver is null)
        {
            throw new InvalidProposalException(
                message: "A proposal needs the version to improve and the version improving it.");
        }
    }

    private static void ValidateProposal(Proposal proposal)
    {
        if (proposal is null)
        {
            throw new InvalidProposalException(message: "The improver proposed nothing.");
        }

        if (string.IsNullOrWhiteSpace(proposal.Description))
        {
            throw new InvalidProposalException(message: "The proposal does not say what it changes.");
        }

        if (string.IsNullOrWhiteSpace(proposal.Prediction))
        {
            throw new InvalidProposalException(message: "The proposal makes no prediction.");
        }

        if (string.IsNullOrWhiteSpace(proposal.Falsifier))
        {
            throw new InvalidProposalException(message: "The proposal does not say what would disprove it.");
        }

        if (proposal.Change is null || proposal.Change.IsEmpty)
        {
            throw new InvalidProposalException(message: "The proposal changes nothing.");
        }
    }
}
