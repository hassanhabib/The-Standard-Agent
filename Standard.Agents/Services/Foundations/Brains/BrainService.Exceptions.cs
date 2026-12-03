// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Net;
using System.Text;
using RESTFulSense.Exceptions;
using Standard.Agents.Models.Foundations.Brains.Exceptions;
using Xeptions;

namespace Standard.Agents.Services.Foundations.Brains;

public partial class BrainService
{
    private delegate ValueTask<string> ReturningStringFunction();

    private async ValueTask<string> TryCatch(ReturningStringFunction returningStringFunction)
    {
        try
        {
            return await returningStringFunction();
        }
        catch (InvalidBrainException invalidBrainException)
        {
            throw await CreateAndLogValidationExceptionAsync(invalidBrainException);
        }
        catch (HttpResponseBadRequestException httpResponseBadRequestException)
        {
            var invalidBrainException =
    new InvalidBrainException(
        message: "Invalid brain request. Please correct the error and try again.");

            invalidBrainException.AddData(httpResponseBadRequestException.Data);

            throw await CreateAndLogDependencyValidationExceptionAsync(invalidBrainException);
        }
        catch (HttpResponseUnauthorizedException httpResponseUnauthorizedException)
        {
            throw await CreateAndLogCriticalDependencyExceptionAsync(
                httpResponseUnauthorizedException);
        }
        catch (HttpResponseForbiddenException httpResponseForbiddenException)
        {
            throw await CreateAndLogCriticalDependencyExceptionAsync(
                httpResponseForbiddenException);
        }
        catch (HttpResponseNotFoundException httpResponseNotFoundException)
        {
            throw await CreateAndLogCriticalDependencyExceptionAsync(
                httpResponseNotFoundException);
        }
        catch (HttpResponseUrlNotFoundException httpResponseUrlNotFoundException)
        {
            throw await CreateAndLogCriticalDependencyExceptionAsync(
                httpResponseUrlNotFoundException);
        }
        catch (HttpResponseInternalServerErrorException httpResponseInternalServerErrorException)
        {
            throw await CreateAndLogDependencyExceptionAsync(
                httpResponseInternalServerErrorException);
        }
        catch (HttpResponseServiceUnavailableException httpResponseServiceUnavailableException)
        {
            throw await CreateAndLogDependencyExceptionAsync(
                httpResponseServiceUnavailableException);
        }
        catch (HttpRequestException httpRequestException)
            when (httpRequestException.StatusCode is not null)
        {
            throw await CreateAndLogAnsweredWithErrorExceptionAsync(httpRequestException);
        }
        catch (HttpRequestException httpRequestException)
        {
            throw await CreateAndLogUnreachableExceptionAsync(httpRequestException);
        }
        catch (Exception exception)
        {
            var failedBrainServiceException =
                new FailedBrainServiceException(
                    message: "Failed brain service error occurred, contact support.",
                    innerException: exception);

            throw await CreateAndLogServiceExceptionAsync(failedBrainServiceException);
        }
    }

    private async ValueTask<Exception> MapStreamExceptionAsync(Exception exception) =>
        exception switch
        {
            InvalidBrainException invalidBrainException =>
                await CreateAndLogValidationExceptionAsync(invalidBrainException),

            HttpRequestException { StatusCode: not null } answeredWithError =>
                await CreateAndLogAnsweredWithErrorExceptionAsync(answeredWithError),

            HttpRequestException httpRequestException =>
                await CreateAndLogUnreachableExceptionAsync(httpRequestException),

            _ => await CreateAndLogServiceExceptionAsync(
                new FailedBrainServiceException(
                    message: "Failed brain service error occurred, contact support.",
                    innerException: exception))
        };

    private async ValueTask<BrainValidationException> CreateAndLogValidationExceptionAsync(
        Xeption? exception)
    {
        var brainValidationException =
            new BrainValidationException(
                message: "Brain validation error occurred, fix the error and try again.",
                innerException: exception);

        await this.loggingBroker.LogErrorAsync(brainValidationException);

        return brainValidationException;
    }

    private async ValueTask<BrainDependencyValidationException> CreateAndLogDependencyValidationExceptionAsync(
        Xeption? exception)
    {
        var brainDependencyValidationException =
            new BrainDependencyValidationException(
                message: "Brain dependency validation error occurred, fix the error and try again.",
                innerException: exception);

        await this.loggingBroker.LogErrorAsync(brainDependencyValidationException);

        return brainDependencyValidationException;
    }

    // Nothing answered at all: a refused connection, a name that resolves to nothing, a request that
    // never left the machine (SPEC.md §4.10, v1.14). Localised to a sentence about the address
    // rather than "contact support", because the person's next step is the address and whatever
    // should be listening at it. The native fault stays as the inner exception for whoever
    // investigates, and it is still critical: a brain that cannot be reached is configuration.
    private async ValueTask<BrainDependencyException> CreateAndLogUnreachableExceptionAsync(
        HttpRequestException httpRequestException)
    {
        var unreachableBrainException =
            new UnreachableBrainException(
                message: "Nothing answered at the brain's address. Check that the address is right "
                    + "and that the service is running.",
                innerException: httpRequestException);

        var brainDependencyException =
            new BrainDependencyException(
                message: "Brain dependency error occurred, contact support.",
                innerException: unreachableBrainException);

        await this.loggingBroker.LogCriticalAsync(brainDependencyException);

        return brainDependencyException;
    }

    // Something answered, and answered with an error: the provider is running and failed this
    // request (SPEC.md §4.10, v1.20). That is not the address to check, so it is never reported as
    // unreachable, and the sentence names the status, because "502" and "401" send a person to
    // different places.
    private async ValueTask<BrainDependencyException> CreateAndLogAnsweredWithErrorExceptionAsync(
        HttpRequestException httpRequestException)
    {
        string status = StatusOf(httpRequestException.StatusCode!.Value);

        var failedBrainDependencyException =
            new FailedBrainDependencyException(
                message: $"The brain answered {status}. It is running but failed this "
                    + "request: try again, or check the provider.",
                innerException: httpRequestException);

        var brainDependencyException =
            new BrainDependencyException(
                message: "Brain dependency error occurred, contact support.",
                innerException: failedBrainDependencyException);

        await this.loggingBroker.LogErrorAsync(brainDependencyException);

        return brainDependencyException;
    }

    // 502 reads "502 Bad Gateway": the status's own name, spaced, so no table of phrases has to
    // be kept beside the enum it already is. A code the enum does not name is the number alone.
    private static string StatusOf(HttpStatusCode statusCode)
    {
        int code = (int)statusCode;

        if (Enum.IsDefined(statusCode) is false)
        {
            return $"{code}";
        }

        var status = new StringBuilder().Append(code).Append(' ');

        foreach (char letter in statusCode.ToString())
        {
            if (char.IsUpper(letter) && status[^1] != ' ')
            {
                status.Append(' ');
            }

            status.Append(letter);
        }

        return status.ToString();
    }

    private async ValueTask<BrainDependencyException> CreateAndLogCriticalDependencyExceptionAsync(
        Exception exception)
    {
        var failedBrainDependencyException =
            new FailedBrainDependencyException(
                message: "Failed brain dependency error occurred, contact support.",
                innerException: exception);

        var brainDependencyException =
            new BrainDependencyException(
                message: "Brain dependency error occurred, contact support.",
                innerException: failedBrainDependencyException);

        await this.loggingBroker.LogCriticalAsync(brainDependencyException);

        return brainDependencyException;
    }

    private async ValueTask<BrainDependencyException> CreateAndLogDependencyExceptionAsync(
        Exception exception)
    {
        var failedBrainDependencyException =
            new FailedBrainDependencyException(
                message: "Failed brain dependency error occurred, contact support.",
                innerException: exception);

        var brainDependencyException =
            new BrainDependencyException(
                message: "Brain dependency error occurred, contact support.",
                innerException: failedBrainDependencyException);

        await this.loggingBroker.LogErrorAsync(brainDependencyException);

        return brainDependencyException;
    }

    private async ValueTask<BrainServiceException> CreateAndLogServiceExceptionAsync(
        Xeption? exception)
    {
        var brainServiceException =
            new BrainServiceException(
                message: "Brain service error occurred, contact support.",
                innerException: exception);

        await this.loggingBroker.LogErrorAsync(brainServiceException);

        return brainServiceException;
    }
}
