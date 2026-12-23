// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Exceptions;
using Xeptions;

namespace Standard.Agents.Improvements.Services.Foundations.Acceptances;

public partial class AcceptanceService
{
    private async ValueTask<T> TryCatch<T>(Func<ValueTask<T>> returningFunction)
    {
        try
        {
            return await returningFunction();
        }
        catch (InvalidAcceptanceException invalidAcceptanceException)
        {
            throw await CreateAndLogValidationExceptionAsync(invalidAcceptanceException);
        }

        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or HttpRequestException)
        {
            var dependencyException = new AcceptanceDependencyException(
                message: "Acceptance dependency error occurred, contact support.",
                innerException: new FailedAcceptanceDependencyException(
                    message: "Failed acceptance dependency error occurred, contact support.",
                    innerException: exception));

            await this.loggingBroker.LogErrorAsync(dependencyException);

            throw dependencyException;
        }
        catch (Exception exception) when (exception is not Xeption and not OperationCanceledException)
        {
            var serviceException = new AcceptanceServiceException(
                message: "Acceptance service error occurred, contact support.",
                innerException: new FailedAcceptanceServiceException(
                    message: "Failed acceptance service error occurred, contact support.",
                    innerException: exception));

            await this.loggingBroker.LogErrorAsync(serviceException);

            throw serviceException;
        }
    }

    private async ValueTask<AcceptanceValidationException> CreateAndLogValidationExceptionAsync(Xeption exception)
    {
        var validationException = new AcceptanceValidationException(
            message: "Acceptance validation error occurred, fix the error and try again.",
            innerException: exception);

        await this.loggingBroker.LogErrorAsync(validationException);

        return validationException;
    }
}
