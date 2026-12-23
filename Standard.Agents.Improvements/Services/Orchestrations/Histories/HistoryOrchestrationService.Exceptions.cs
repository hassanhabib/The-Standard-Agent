// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Exceptions;
using Xeptions;

namespace Standard.Agents.Improvements.Services.Orchestrations.Histories;

public partial class HistoryOrchestrationService
{
    private async ValueTask<T> TryCatch<T>(Func<ValueTask<T>> returningFunction)
    {
        try
        {
            return await returningFunction();
        }
        catch (InvalidHistoryOrchestrationException invalidException)
        {
            throw await CreateAndLogAsync(new HistoryOrchestrationValidationException(
                message: "History orchestration validation error occurred, fix the error and try again.",
                innerException: invalidException));
        }
        catch (ExperimentLogValidationException exception)
        {
            throw await CreateAndLogAsync(new HistoryOrchestrationDependencyValidationException(
                message: "History orchestration dependency validation error occurred, fix the error and try again.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (SnapshotValidationException exception)
        {
            throw await CreateAndLogAsync(new HistoryOrchestrationDependencyValidationException(
                message: "History orchestration dependency validation error occurred, fix the error and try again.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (ExperimentLogDependencyException exception)
        {
            throw await CreateAndLogAsync(new HistoryOrchestrationDependencyException(
                message: "History orchestration dependency error occurred, contact support.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (ExperimentLogServiceException exception)
        {
            throw await CreateAndLogAsync(new HistoryOrchestrationDependencyException(
                message: "History orchestration dependency error occurred, contact support.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (SnapshotDependencyException exception)
        {
            throw await CreateAndLogAsync(new HistoryOrchestrationDependencyException(
                message: "History orchestration dependency error occurred, contact support.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (SnapshotServiceException exception)
        {
            throw await CreateAndLogAsync(new HistoryOrchestrationDependencyException(
                message: "History orchestration dependency error occurred, contact support.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (Exception exception) when (exception is not Xeption and not OperationCanceledException)
        {
            throw await CreateAndLogAsync(new HistoryOrchestrationServiceException(
                message: "History orchestration service error occurred, contact support.",
                innerException: new FailedHistoryOrchestrationServiceException(
                    message: "Failed history orchestration service error occurred, contact support.",
                    innerException: exception)));
        }
    }

    private async ValueTask<Xeption> CreateAndLogAsync(Xeption exception)
    {
        await this.loggingBroker.LogErrorAsync(exception);

        return exception;
    }
}
