//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.IO;

/// <summary>
/// The shared guarded-enumeration loop behind every <see cref="IFileSystem"/> implementation:
/// recoverable failures skip or retry per the configured error-recovery policy, and a retry
/// restarts the enumerator while skipping entries already yielded so callers never observe
/// duplicates.
/// </summary>
internal static class GuardedEnumeration {
    /// <summary>
    /// Enumerates entries with the shared retry/skip semantics.
    /// </summary>
    /// <typeparam name="TEnumerator">The underlying enumerator type.</typeparam>
    /// <param name="attempts">The inclusive attempt count.</param>
    /// <param name="createEnumerator">Creates a fresh enumerator for one attempt.</param>
    /// <param name="moveNext">Advances the enumerator; <see langword="false"/> when exhausted.</param>
    /// <param name="selectEntry">Projects the current raw item, or <see langword="null"/> to skip it without counting it as yielded.</param>
    /// <param name="ignoreInaccessible">Whether inaccessible entries are skipped.</param>
    /// <param name="errorRecovery">The configured error-recovery policy.</param>
    /// <returns>The yielded entries.</returns>
    internal static IEnumerable<FileSystemEntry> EnumerateWithRetry<TEnumerator>(
        int attempts,
        Func<TEnumerator> createEnumerator,
        Func<TEnumerator, bool> moveNext,
        Func<TEnumerator, FileSystemEntry?> selectEntry,
        bool ignoreInaccessible,
        FileQueryErrorRecoveryOptions errorRecovery
    )
        where TEnumerator : class, IDisposable {
        var yielded = 0;
        var attempt = 0;
        var skip = 0;
        TEnumerator? enumerator = null;

        try {
            while(attempt < attempts) {
                FileSystemEntry? entry;

                try {
                    enumerator ??= CreateWithSkip(createEnumerator, moveNext, ref skip);

                    if(enumerator is null) {
                        yield break;
                    }

                    if(!moveNext(enumerator)) {
                        enumerator.Dispose();
                        enumerator = null;
                        yield break;
                    }

                    entry = selectEntry(enumerator);
                }
                catch(Exception ex) when(FileSystemGuards.IsRecoverable(ex)) {
                    enumerator?.Dispose();
                    enumerator = null;

                    if(FileSystemGuards.ShouldSkip(ignoreInaccessible, errorRecovery, attempt, attempts)) {
                        yield break;
                    }

                    if(errorRecovery.Action is FileQueryErrorAction.Retry && attempt < attempts - 1) {
                        attempt++;
                        skip = yielded;
                        continue;
                    }

                    throw;
                }

                if(entry is null) {
                    continue;
                }

                yielded++;
                yield return entry.Value;
            }
        }
        finally {
            enumerator?.Dispose();
        }
    }

    /// <summary>
    /// Asynchronously enumerates entries with the shared retry/skip semantics, honoring
    /// cancellation between entries.
    /// </summary>
    /// <typeparam name="TEnumerator">The underlying enumerator type.</typeparam>
    /// <param name="attempts">The inclusive attempt count.</param>
    /// <param name="createEnumerator">Creates a fresh enumerator for one attempt.</param>
    /// <param name="moveNext">Advances the enumerator; <see langword="false"/> when exhausted.</param>
    /// <param name="selectEntry">Projects the current raw item, or <see langword="null"/> to skip it without counting it as yielded.</param>
    /// <param name="ignoreInaccessible">Whether inaccessible entries are skipped.</param>
    /// <param name="errorRecovery">The configured error-recovery policy.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The asynchronously yielded entries.</returns>
    internal static async IAsyncEnumerable<FileSystemEntry> EnumerateWithRetryAsync<TEnumerator>(
        int attempts,
        Func<TEnumerator> createEnumerator,
        Func<TEnumerator, bool> moveNext,
        Func<TEnumerator, FileSystemEntry?> selectEntry,
        bool ignoreInaccessible,
        FileQueryErrorRecoveryOptions errorRecovery,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default
    )
        where TEnumerator : class, IDisposable {
        var yielded = 0;
        var attempt = 0;
        var skip = 0;
        TEnumerator? enumerator = null;

        try {
            while(attempt < attempts) {
                cancellationToken.ThrowIfCancellationRequested();
                FileSystemEntry? entry;

                try {
                    enumerator ??= CreateWithSkip(createEnumerator, moveNext, ref skip);

                    if(enumerator is null) {
                        yield break;
                    }

                    if(!moveNext(enumerator)) {
                        enumerator.Dispose();
                        enumerator = null;
                        yield break;
                    }

                    entry = selectEntry(enumerator);
                }
                catch(Exception ex) when(FileSystemGuards.IsRecoverable(ex)) {
                    enumerator?.Dispose();
                    enumerator = null;

                    if(FileSystemGuards.ShouldSkip(ignoreInaccessible, errorRecovery, attempt, attempts)) {
                        yield break;
                    }

                    if(errorRecovery.Action is FileQueryErrorAction.Retry && attempt < attempts - 1) {
                        attempt++;
                        skip = yielded;
                        continue;
                    }

                    throw;
                }

                if(entry is null) {
                    continue;
                }

                yielded++;
                yield return entry.Value;
            }
        }
        finally {
            enumerator?.Dispose();
        }

        await Task.CompletedTask.ConfigureAwait(false);
    }

    /// <summary>
    /// Creates an enumerator for a fresh attempt and consumes the already-yielded prefix.
    /// </summary>
    /// <typeparam name="TEnumerator">The underlying enumerator type.</typeparam>
    /// <param name="createEnumerator">Creates the enumerator.</param>
    /// <param name="moveNext">Advances the enumerator; <see langword="false"/> when exhausted.</param>
    /// <param name="skip">The number of already-yielded entries to skip; decremented as consumed.</param>
    /// <returns>The positioned enumerator, or <see langword="null"/> when exhausted during the skip.</returns>
    private static TEnumerator? CreateWithSkip<TEnumerator>(
        Func<TEnumerator> createEnumerator,
        Func<TEnumerator, bool> moveNext,
        ref int skip
    )
        where TEnumerator : class, IDisposable {
        var enumerator = createEnumerator();

        while(skip > 0) {
            if(!moveNext(enumerator)) {
                enumerator.Dispose();
                return null;
            }

            skip--;
        }

        return enumerator;
    }
}
