// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Exceptions;
using Xeptions;

namespace Standard.Agents.Improvements.Services.Foundations.ExperimentLogs;

public partial class ExperimentLogService
{
    private async ValueTask<T> TryCatch<T>(Func<ValueTask<T>> returningFunction)
    {
        try
        {
            return await returningFunction();
        }
        catch (InvalidExperimentLogException invalidExperimentLogException)
        {
            throw await CreateAndLogValidationExceptionAsync(invalidExperimentLogException);
        }

        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or HttpRequestException)
        {
            var dependencyException = new ExperimentLogDependencyException(
                message: "Experiment log dependency error occurred, contact support.",
                innerException: new FailedExperimentLogDependencyException(
                    message: "Failed experiment log dependency error occurred, contact support.",
                    innerException: exception));

            await this.loggingBroker.LogErrorAsync(dependencyException);

            throw dependencyException;
        }
        catch (Exception exception) when (exception is not Xeption and not OperationCanceledException)
        {
            var serviceException = new ExperimentLogServiceException(
                message: "Experiment log service error occurred, contact support.",
                innerException: new FailedExperimentLogServiceException(
                    message: "Failed experiment log service error occurred, contact support.",
                    innerException: exception));

            await this.loggingBroker.LogErrorAsync(serviceException);

            throw serviceException;
        }
    }

    private async ValueTask<ExperimentLogValidationException> CreateAndLogValidationExceptionAsync(Xeption exception)
    {
        var validationException = new ExperimentLogValidationException(
            message: "Experiment log validation error occurred, fix the error and try again.",
            innerException: exception);

        await this.loggingBroker.LogErrorAsync(validationException);

        return validationException;
    }
}
