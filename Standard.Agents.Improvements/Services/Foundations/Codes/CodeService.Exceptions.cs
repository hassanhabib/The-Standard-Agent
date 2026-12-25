// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Exceptions;
using Xeptions;

namespace Standard.Agents.Improvements.Services.Foundations.Codes;

public partial class CodeService
{
    private async ValueTask<T> TryCatch<T>(Func<ValueTask<T>> returningFunction)
    {
        try
        {
            return await returningFunction();
        }
        catch (InvalidCodeException invalidCodeException)
        {
            throw await CreateAndLogValidationExceptionAsync(invalidCodeException);
        }

        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or HttpRequestException)
        {
            var dependencyException = new CodeDependencyException(
                message: "Code dependency error occurred, contact support.",
                innerException: new FailedCodeDependencyException(
                    message: "Failed code dependency error occurred, contact support.",
                    innerException: exception));

            await this.loggingBroker.LogErrorAsync(dependencyException);

            throw dependencyException;
        }
        catch (Exception exception) when (exception is not Xeption and not OperationCanceledException)
        {
            var serviceException = new CodeServiceException(
                message: "Code service error occurred, contact support.",
                innerException: new FailedCodeServiceException(
                    message: "Failed code service error occurred, contact support.",
                    innerException: exception));

            await this.loggingBroker.LogErrorAsync(serviceException);

            throw serviceException;
        }
    }

    private async ValueTask<CodeValidationException> CreateAndLogValidationExceptionAsync(Xeption exception)
    {
        var validationException = new CodeValidationException(
            message: "Code validation error occurred, fix the error and try again.",
            innerException: exception);

        await this.loggingBroker.LogErrorAsync(validationException);

        return validationException;
    }
}
