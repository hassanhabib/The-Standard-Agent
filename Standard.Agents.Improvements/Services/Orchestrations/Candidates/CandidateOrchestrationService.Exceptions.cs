// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Exceptions;
using Xeptions;

namespace Standard.Agents.Improvements.Services.Orchestrations.Candidates;

public partial class CandidateOrchestrationService
{
    private async ValueTask<T> TryCatch<T>(Func<ValueTask<T>> returningFunction)
    {
        try
        {
            return await returningFunction();
        }
        catch (InvalidCandidateOrchestrationException invalidException)
        {
            throw await CreateAndLogAsync(new CandidateOrchestrationValidationException(
                message: "Candidate orchestration validation error occurred, fix the error and try again.",
                innerException: invalidException));
        }
        catch (ProposalValidationException exception)
        {
            throw await CreateAndLogAsync(new CandidateOrchestrationDependencyValidationException(
                message: "Candidate orchestration dependency validation error occurred, fix the error and try again.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (SnapshotValidationException exception)
        {
            throw await CreateAndLogAsync(new CandidateOrchestrationDependencyValidationException(
                message: "Candidate orchestration dependency validation error occurred, fix the error and try again.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (ProposalDependencyException exception)
        {
            throw await CreateAndLogAsync(new CandidateOrchestrationDependencyException(
                message: "Candidate orchestration dependency error occurred, contact support.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (ProposalServiceException exception)
        {
            throw await CreateAndLogAsync(new CandidateOrchestrationDependencyException(
                message: "Candidate orchestration dependency error occurred, contact support.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (SnapshotDependencyException exception)
        {
            throw await CreateAndLogAsync(new CandidateOrchestrationDependencyException(
                message: "Candidate orchestration dependency error occurred, contact support.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (SnapshotServiceException exception)
        {
            throw await CreateAndLogAsync(new CandidateOrchestrationDependencyException(
                message: "Candidate orchestration dependency error occurred, contact support.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (CodeDependencyException exception)
        {
            throw await CreateAndLogAsync(new CandidateOrchestrationDependencyException(
                message: "Candidate orchestration dependency error occurred, contact support.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (CodeServiceException exception)
        {
            throw await CreateAndLogAsync(new CandidateOrchestrationDependencyException(
                message: "Candidate orchestration dependency error occurred, contact support.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (Exception exception) when (exception is not Xeption and not OperationCanceledException)
        {
            throw await CreateAndLogAsync(new CandidateOrchestrationServiceException(
                message: "Candidate orchestration service error occurred, contact support.",
                innerException: new FailedCandidateOrchestrationServiceException(
                    message: "Failed candidate orchestration service error occurred, contact support.",
                    innerException: exception)));
        }
    }

    private async ValueTask<Xeption> CreateAndLogAsync(Xeption exception)
    {
        await this.loggingBroker.LogErrorAsync(exception);

        return exception;
    }
}
