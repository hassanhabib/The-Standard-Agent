// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Exceptions;
using Standard.Agents.Models.Clients.Agents.Exceptions;
using Xeptions;

namespace Standard.Agents.Improvements.Services.Foundations.Evaluations;

public partial class EvaluationService
{
    private async ValueTask<T> TryCatch<T>(Func<ValueTask<T>> returningFunction)
    {
        try
        {
            return await returningFunction();
        }
        catch (InvalidEvaluationException invalidEvaluationException)
        {
            throw await CreateAndLogValidationExceptionAsync(invalidEvaluationException);
        }
        catch (InvalidAgentConfigurationException invalidAgentConfigurationException)
        {
            // The version does not compose: a candidate that cannot be built is refused, with the
            // entry the document names (SPEC.md §4.16, §4.8).
            throw await CreateAndLogValidationExceptionAsync(
                new InvalidEvaluationException(
                    message: $"The version does not compose: {invalidAgentConfigurationException.Message}",
                    innerException: invalidAgentConfigurationException));
        }
        catch (InvalidAgentCompositionException invalidAgentCompositionException)
        {
            throw await CreateAndLogValidationExceptionAsync(
                new InvalidEvaluationException(
                    message: $"The version does not compose: {invalidAgentCompositionException.Message}",
                    innerException: invalidAgentCompositionException));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or HttpRequestException)
        {
            var dependencyException = new EvaluationDependencyException(
                message: "Evaluation dependency error occurred, contact support.",
                innerException: new FailedEvaluationDependencyException(
                    message: "Failed evaluation dependency error occurred, contact support.",
                    innerException: exception));

            await this.loggingBroker.LogErrorAsync(dependencyException);

            throw dependencyException;
        }
        catch (Exception exception) when (exception is not Xeption and not OperationCanceledException)
        {
            var serviceException = new EvaluationServiceException(
                message: "Evaluation service error occurred, contact support.",
                innerException: new FailedEvaluationServiceException(
                    message: "Failed evaluation service error occurred, contact support.",
                    innerException: exception));

            await this.loggingBroker.LogErrorAsync(serviceException);

            throw serviceException;
        }
    }

    private async ValueTask<EvaluationValidationException> CreateAndLogValidationExceptionAsync(Xeption exception)
    {
        var validationException = new EvaluationValidationException(
            message: "Evaluation validation error occurred, fix the error and try again.",
            innerException: exception);

        await this.loggingBroker.LogErrorAsync(validationException);

        return validationException;
    }
}
