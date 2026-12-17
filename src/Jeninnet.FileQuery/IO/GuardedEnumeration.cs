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
        var cursor = new RetryCursor<TEnumerator>(createEnumerator, moveNext, selectEntry, ignoreInaccessible, errorRecovery, attempts);

        try {
            while(cursor.Attempt < attempts) {
                switch(cursor.Advance(out var entry)) {
                    case AdvanceKind.Break:
                        yield break;
                    case AdvanceKind.Retry:
                        cursor.Skip = yielded;
                        continue;
                    default:
                        yielded++;
                        yield return entry!.Value;
                        break;
                }
            }
        }
        finally {
            cursor.DisposeEnumerator();
        }
    }

    /// <summary>
    /// Asynchronously enumerates entries with the shared retry/skip semantics, honoring
    /// cancellation between entries. Enumeration itself stays synchronous (the underlying
    /// providers are synchronous), exactly as the previous async loop behaved.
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
        await Task.Yield();

        foreach(var entry in EnumerateWithRetry(attempts, createEnumerator, moveNext, selectEntry, ignoreInaccessible, errorRecovery)) {
            cancellationToken.ThrowIfCancellationRequested();
            yield return entry;
        }
    }

    /// <summary>
    /// The outcome of one guarded advance through the underlying enumerator.
    /// </summary>
    private enum AdvanceKind {
        /// <summary>An entry is ready to yield.</summary>
        Entry = 0,

        /// <summary>Enumeration is complete (exhausted or skipped by policy).</summary>
        Break = 1,

        /// <summary>The attempt failed recoverably and should be retried from the start.</summary>
        Retry = 2
    }

    /// <summary>
    /// Advances the enumerator by one guarded step: creates it (consuming the already-yielded
    /// prefix) on first use, moves to the next item the selector accepts, and converts
    /// recoverable failures into the shared skip/retry decision.
    /// </summary>
    /// <typeparam name="TEnumerator">The underlying enumerator type.</typeparam>
    /// <param name="createEnumerator">Creates a fresh enumerator for one attempt.</param>
    /// <param name="moveNext">Advances the enumerator; <see langword="false"/> when exhausted.</param>
    /// <param name="selectEntry">Projects the current raw item, or <see langword="null"/> to skip it.</param>
    /// <param name="ignoreInaccessible">Whether inaccessible entries are skipped.</param>
    /// <param name="errorRecovery">The configured error-recovery policy.</param>
    /// <param name="attempt">The current attempt index.</param>
    /// <param name="attempts">The inclusive attempt count.</param>
    /// <param name="skip">The number of already-yielded entries to skip on (re)creation.</param>
    /// <param name="enumerator">The live enumerator, or <see langword="null"/> between attempts.</param>
    /// <param name="entry">The entry to yield when the result is <see cref="AdvanceKind.Entry"/>.</param>
    /// <returns>The step outcome.</returns>
    private sealed class RetryCursor<TEnumerator>(
        Func<TEnumerator> createEnumerator,
        Func<TEnumerator, bool> moveNext,
        Func<TEnumerator, FileSystemEntry?> selectEntry,
        bool ignoreInaccessible,
        FileQueryErrorRecoveryOptions errorRecovery,
        int attempts
    )
        where TEnumerator : class, IDisposable {
        /// <summary>Gets the current attempt index.</summary>
        public int Attempt { get; private set; }

        /// <summary>Gets or sets the number of already-yielded entries to skip on (re)creation.</summary>
        public int Skip {
            get => _skip;
            set => _skip = value;
        }

        private int _skip;

        private TEnumerator? _enumerator;

        /// <summary>
        /// Advances by one guarded step: creates the enumerator (consuming the already-yielded
        /// prefix) on first use, moves to the next item the selector accepts, and converts
        /// recoverable failures into the shared skip/retry decision.
        /// </summary>
        /// <param name="entry">The entry to yield when the result is <see cref="AdvanceKind.Entry"/>.</param>
        /// <returns>The step outcome.</returns>
        public AdvanceKind Advance(out FileSystemEntry? entry) {
            entry = null;

            try {
                _enumerator ??= CreateWithSkip(createEnumerator, moveNext, ref _skip);

                if(_enumerator is null) {
                    return AdvanceKind.Break;
                }

                while(moveNext(_enumerator)) {
                    entry = selectEntry(_enumerator);

                    if(entry is not null) {
                        return AdvanceKind.Entry;
                    }
                }

                _enumerator.Dispose();
                _enumerator = null;
                return AdvanceKind.Break;
            }
            catch(Exception ex) when(FileSystemGuards.IsRecoverable(ex)) {
                _enumerator?.Dispose();
                _enumerator = null;

                if(FileSystemGuards.ShouldSkip(ignoreInaccessible, errorRecovery, Attempt, attempts)) {
                    return AdvanceKind.Break;
                }

                if(errorRecovery.Action is FileQueryErrorAction.Retry && Attempt < attempts - 1) {
                    Attempt++;
                    return AdvanceKind.Retry;
                }

                throw;
            }
        }

        /// <summary>Disposes the live enumerator, if any.</summary>
        public void DisposeEnumerator() {
            _enumerator?.Dispose();
            _enumerator = null;
        }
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
