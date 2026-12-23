// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Exceptions;
using Xeptions;

namespace Standard.Agents.Improvements.Services.Foundations.Proposals;

public partial class ProposalService
{
    private async ValueTask<T> TryCatch<T>(Func<ValueTask<T>> returningFunction)
    {
        try
        {
            return await returningFunction();
        }
        catch (InvalidProposalException invalidProposalException)
        {
            throw await CreateAndLogValidationExceptionAsync(invalidProposalException);
        }
        catch (System.Text.Json.JsonException jsonException)
        {
            // An improver that answered with something other than a proposal proposed nothing.
            throw await CreateAndLogValidationExceptionAsync(
                new InvalidProposalException(
                    message: $"The improver did not answer with a proposal: {jsonException.Message}",
                    innerException: jsonException));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or HttpRequestException)
        {
            var dependencyException = new ProposalDependencyException(
                message: "Proposal dependency error occurred, contact support.",
                innerException: new FailedProposalDependencyException(
                    message: "Failed proposal dependency error occurred, contact support.",
                    innerException: exception));

            await this.loggingBroker.LogErrorAsync(dependencyException);

            throw dependencyException;
        }
        catch (Exception exception) when (exception is not Xeption and not OperationCanceledException)
        {
            var serviceException = new ProposalServiceException(
                message: "Proposal service error occurred, contact support.",
                innerException: new FailedProposalServiceException(
                    message: "Failed proposal service error occurred, contact support.",
                    innerException: exception));

            await this.loggingBroker.LogErrorAsync(serviceException);

            throw serviceException;
        }
    }

    private async ValueTask<ProposalValidationException> CreateAndLogValidationExceptionAsync(Xeption exception)
    {
        var validationException = new ProposalValidationException(
            message: "Proposal validation error occurred, fix the error and try again.",
            innerException: exception);

        await this.loggingBroker.LogErrorAsync(validationException);

        return validationException;
    }
}
