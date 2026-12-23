// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Exceptions;
using Xeptions;

namespace Standard.Agents.Improvements.Services.Coordinations.Improvements;

public partial class ImprovementCoordinationService
{
    private async ValueTask<T> TryCatch<T>(Func<ValueTask<T>> returningFunction)
    {
        try
        {
            return await returningFunction();
        }
        catch (InvalidImprovementCoordinationException invalidException)
        {
            throw await CreateAndLogAsync(new ImprovementCoordinationValidationException(
                message: "Improvement coordination validation error occurred, fix the error and try again.",
                innerException: invalidException));
        }
        catch (CandidateOrchestrationValidationException exception)
        {
            throw await CreateAndLogAsync(new ImprovementCoordinationDependencyValidationException(
                message: "Improvement coordination dependency validation error occurred, fix the error and try again.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (CandidateOrchestrationDependencyValidationException exception)
        {
            throw await CreateAndLogAsync(new ImprovementCoordinationDependencyValidationException(
                message: "Improvement coordination dependency validation error occurred, fix the error and try again.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (AssessmentOrchestrationValidationException exception)
        {
            throw await CreateAndLogAsync(new ImprovementCoordinationDependencyValidationException(
                message: "Improvement coordination dependency validation error occurred, fix the error and try again.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (AssessmentOrchestrationDependencyValidationException exception)
        {
            throw await CreateAndLogAsync(new ImprovementCoordinationDependencyValidationException(
                message: "Improvement coordination dependency validation error occurred, fix the error and try again.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (HistoryOrchestrationValidationException exception)
        {
            throw await CreateAndLogAsync(new ImprovementCoordinationDependencyValidationException(
                message: "Improvement coordination dependency validation error occurred, fix the error and try again.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (HistoryOrchestrationDependencyValidationException exception)
        {
            throw await CreateAndLogAsync(new ImprovementCoordinationDependencyValidationException(
                message: "Improvement coordination dependency validation error occurred, fix the error and try again.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (CandidateOrchestrationDependencyException exception)
        {
            throw await CreateAndLogAsync(new ImprovementCoordinationDependencyException(
                message: "Improvement coordination dependency error occurred, contact support.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (CandidateOrchestrationServiceException exception)
        {
            throw await CreateAndLogAsync(new ImprovementCoordinationDependencyException(
                message: "Improvement coordination dependency error occurred, contact support.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (AssessmentOrchestrationDependencyException exception)
        {
            throw await CreateAndLogAsync(new ImprovementCoordinationDependencyException(
                message: "Improvement coordination dependency error occurred, contact support.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (AssessmentOrchestrationServiceException exception)
        {
            throw await CreateAndLogAsync(new ImprovementCoordinationDependencyException(
                message: "Improvement coordination dependency error occurred, contact support.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (HistoryOrchestrationDependencyException exception)
        {
            throw await CreateAndLogAsync(new ImprovementCoordinationDependencyException(
                message: "Improvement coordination dependency error occurred, contact support.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (HistoryOrchestrationServiceException exception)
        {
            throw await CreateAndLogAsync(new ImprovementCoordinationDependencyException(
                message: "Improvement coordination dependency error occurred, contact support.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (Exception exception) when (exception is not Xeption and not OperationCanceledException)
        {
            throw await CreateAndLogAsync(new ImprovementCoordinationServiceException(
                message: "Improvement coordination service error occurred, contact support.",
                innerException: new FailedImprovementCoordinationServiceException(
                    message: "Failed improvement coordination service error occurred, contact support.",
                    innerException: exception)));
        }
    }

    private async ValueTask<Xeption> CreateAndLogAsync(Xeption exception)
    {
        await this.loggingBroker.LogErrorAsync(exception);

        return exception;
    }
}
