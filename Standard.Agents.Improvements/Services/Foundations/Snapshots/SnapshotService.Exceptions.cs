// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Exceptions;
using Xeptions;

namespace Standard.Agents.Improvements.Services.Foundations.Snapshots;

public partial class SnapshotService
{
    private async ValueTask<T> TryCatch<T>(Func<ValueTask<T>> returningFunction)
    {
        try
        {
            return await returningFunction();
        }
        catch (InvalidSnapshotException invalidSnapshotException)
        {
            var validationException = new SnapshotValidationException(
                message: "Snapshot validation error occurred, fix the error and try again.",
                innerException: invalidSnapshotException);

            await this.loggingBroker.LogErrorAsync(validationException);

            throw validationException;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            var dependencyException = new SnapshotDependencyException(
                message: "Snapshot dependency error occurred, contact support.",
                innerException: new FailedSnapshotDependencyException(
                    message: "Failed snapshot dependency error occurred, contact support.",
                    innerException: exception));

            await this.loggingBroker.LogErrorAsync(dependencyException);

            throw dependencyException;
        }
        catch (Exception exception) when (exception is not Xeption and not OperationCanceledException)
        {
            var serviceException = new SnapshotServiceException(
                message: "Snapshot service error occurred, contact support.",
                innerException: new FailedSnapshotServiceException(
                    message: "Failed snapshot service error occurred, contact support.",
                    innerException: exception));

            await this.loggingBroker.LogErrorAsync(serviceException);

            throw serviceException;
        }
    }
}
