// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Exceptions;
using Xeptions;

namespace Standard.Agents.Improvements.Services.Orchestrations.Assessments;

public partial class AssessmentOrchestrationService
{
    private async ValueTask<T> TryCatch<T>(Func<ValueTask<T>> returningFunction)
    {
        try
        {
            return await returningFunction();
        }
        catch (InvalidAssessmentOrchestrationException invalidException)
        {
            throw await CreateAndLogAsync(new AssessmentOrchestrationValidationException(
                message: "Assessment orchestration validation error occurred, fix the error and try again.",
                innerException: invalidException));
        }
        catch (RequiredTestValidationException exception)
        {
            throw await CreateAndLogAsync(new AssessmentOrchestrationDependencyValidationException(
                message: "Assessment orchestration dependency validation error occurred, fix the error and try again.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (EvaluationValidationException exception)
        {
            throw await CreateAndLogAsync(new AssessmentOrchestrationDependencyValidationException(
                message: "Assessment orchestration dependency validation error occurred, fix the error and try again.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (AcceptanceValidationException exception)
        {
            throw await CreateAndLogAsync(new AssessmentOrchestrationDependencyValidationException(
                message: "Assessment orchestration dependency validation error occurred, fix the error and try again.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (RequiredTestDependencyException exception)
        {
            throw await CreateAndLogAsync(new AssessmentOrchestrationDependencyException(
                message: "Assessment orchestration dependency error occurred, contact support.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (RequiredTestServiceException exception)
        {
            throw await CreateAndLogAsync(new AssessmentOrchestrationDependencyException(
                message: "Assessment orchestration dependency error occurred, contact support.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (EvaluationDependencyException exception)
        {
            throw await CreateAndLogAsync(new AssessmentOrchestrationDependencyException(
                message: "Assessment orchestration dependency error occurred, contact support.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (EvaluationServiceException exception)
        {
            throw await CreateAndLogAsync(new AssessmentOrchestrationDependencyException(
                message: "Assessment orchestration dependency error occurred, contact support.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (AcceptanceDependencyException exception)
        {
            throw await CreateAndLogAsync(new AssessmentOrchestrationDependencyException(
                message: "Assessment orchestration dependency error occurred, contact support.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (AcceptanceServiceException exception)
        {
            throw await CreateAndLogAsync(new AssessmentOrchestrationDependencyException(
                message: "Assessment orchestration dependency error occurred, contact support.",
                innerException: exception.InnerException as Xeption ?? exception));
        }
        catch (Exception exception) when (exception is not Xeption and not OperationCanceledException)
        {
            throw await CreateAndLogAsync(new AssessmentOrchestrationServiceException(
                message: "Assessment orchestration service error occurred, contact support.",
                innerException: new FailedAssessmentOrchestrationServiceException(
                    message: "Failed assessment orchestration service error occurred, contact support.",
                    innerException: exception)));
        }
    }

    private async ValueTask<Xeption> CreateAndLogAsync(Xeption exception)
    {
        await this.loggingBroker.LogErrorAsync(exception);

        return exception;
    }
}
