// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Exceptions;
using Xeptions;

namespace Standard.Agents.Improvements.Services.Foundations.RequiredTests;

public partial class RequiredTestService
{
    private async ValueTask<T> TryCatch<T>(Func<ValueTask<T>> returningFunction)
    {
        try
        {
            return await returningFunction();
        }
        catch (InvalidRequiredTestException invalidRequiredTestException)
        {
            throw await CreateAndLogValidationExceptionAsync(invalidRequiredTestException);
        }

        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or HttpRequestException)
        {
            var dependencyException = new RequiredTestDependencyException(
                message: "Required test dependency error occurred, contact support.",
                innerException: new FailedRequiredTestDependencyException(
                    message: "Failed required test dependency error occurred, contact support.",
                    innerException: exception));

            await this.loggingBroker.LogErrorAsync(dependencyException);

            throw dependencyException;
        }
        catch (Exception exception) when (exception is not Xeption and not OperationCanceledException)
        {
            var serviceException = new RequiredTestServiceException(
                message: "Required test service error occurred, contact support.",
                innerException: new FailedRequiredTestServiceException(
                    message: "Failed required test service error occurred, contact support.",
                    innerException: exception));

            await this.loggingBroker.LogErrorAsync(serviceException);

            throw serviceException;
        }
    }

    private async ValueTask<RequiredTestValidationException> CreateAndLogValidationExceptionAsync(Xeption exception)
    {
        var validationException = new RequiredTestValidationException(
            message: "Required test validation error occurred, fix the error and try again.",
            innerException: exception);

        await this.loggingBroker.LogErrorAsync(validationException);

        return validationException;
    }
}
