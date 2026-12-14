// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.Extensions.VectorData;
using Npgsql;
using Microsoft.Shared.Diagnostics;
using static Microsoft.Extensions.VectorData.VectorStoreErrorHandler;

namespace CommunityToolkit.VectorData.PgVector;

internal static class PostgresUtils
{
    /// <summary>
    /// Wraps an <see cref="IAsyncEnumerable{T}"/> in an <see cref="IAsyncEnumerable{T}"/> that will throw a <see cref="VectorStoreException"/>
    /// if an exception is thrown while iterating over the original enumerator.
    /// </summary>
    /// <typeparam name="T">The type of the items in the async enumerable.</typeparam>
    /// <param name="asyncEnumerable">The async enumerable to wrap.</param>
    /// <param name="operationName">The name of the operation being performed.</param>
    /// <param name="metadata">The vector store metadata to describe the type of database.</param>
    /// <returns>An async enumerable that will throw a <see cref="VectorStoreException"/> if an exception is thrown while iterating over the original enumerator.</returns>
    public static async IAsyncEnumerable<T> WrapAsyncEnumerableAsync<T>(
        IAsyncEnumerable<T> asyncEnumerable,
        string operationName,
        VectorStoreMetadata metadata)
    {
        var errorHandlingEnumerable = new ConfiguredCancelableErrorHandlingAsyncEnumerable<T, NpgsqlException>(
            asyncEnumerable.ConfigureAwait(false),
            metadata,
            operationName);

#pragma warning disable CA2007 // Consider calling ConfigureAwait on the awaited task: False Positive
        await foreach (var item in errorHandlingEnumerable.ConfigureAwait(false))
#pragma warning restore CA2007 // Consider calling ConfigureAwait on the awaited task
        {
            yield return item;
        }
    }

    /// <summary>
    /// Wraps an <see cref="IAsyncEnumerable{T}"/> in an <see cref="IAsyncEnumerable{T}"/> that will throw a <see cref="VectorStoreException"/>
    /// if an exception is thrown while iterating over the original enumerator.
    /// </summary>
    /// <typeparam name="T">The type of the items in the async enumerable.</typeparam>
    /// <param name="asyncEnumerable">The async enumerable to wrap.</param>
    /// <param name="operationName">The name of the operation being performed.</param>
    /// <param name="metadata">The collection metadata to describe the type of database.</param>
    /// <returns>An async enumerable that will throw a <see cref="VectorStoreException"/> if an exception is thrown while iterating over the original enumerator.</returns>
    public static async IAsyncEnumerable<T> WrapAsyncEnumerableAsync<T>(
        IAsyncEnumerable<T> asyncEnumerable,
        string operationName,
        VectorStoreCollectionMetadata metadata)
    {
        var errorHandlingEnumerable = new ConfiguredCancelableErrorHandlingAsyncEnumerable<T, NpgsqlException>(
            asyncEnumerable.ConfigureAwait(false),
            metadata,
            operationName);

#pragma warning disable CA2007 // Consider calling ConfigureAwait on the awaited task: False Positive
        await foreach (var item in errorHandlingEnumerable.ConfigureAwait(false))
#pragma warning restore CA2007 // Consider calling ConfigureAwait on the awaited task
        {
            yield return item;
        }
    }

    internal static NpgsqlDataSource CreateDataSource(string connectionString)
    {
        Throw.IfNullOrWhitespace(connectionString);

        NpgsqlDataSourceBuilder sourceBuilder = new(connectionString);
        sourceBuilder.UseVector();
        return sourceBuilder.Build();
    }

    // Npgsql's .NET Standard build defines its own copies of DbDataSource, DbBatch, DbBatchCommand and
    // DbBatchCommandCollection, while its .NET 8+ build uses the ones in System.Data.Common and does not forward them.
    // Our .NET Standard build is what .NET 8 and 9 apps load, so it must not reference members declared on those four
    // types (for example DbDataSource.ConnectionString or DbBatch.ExecuteNonQueryAsync), or those apps fail with a
    // TypeLoadException. The helpers below reach the same functionality through Npgsql's own types, System.Data types
    // or interfaces; PostgresNetStandardBuildTests checks the compiled .NET Standard build.

    internal static string GetDatabaseName(NpgsqlDataSource dataSource)
    {
        using NpgsqlConnection connection = dataSource.CreateConnection();
        return new NpgsqlConnectionStringBuilder(connection.ConnectionString).Database!;
    }

    internal static void ClearBatchCommands(NpgsqlBatch batch)
        => ((ICollection<NpgsqlBatchCommand>)batch.BatchCommands).Clear();

    internal static async Task ExecuteBatchNonQueryAsync(NpgsqlBatch batch, CancellationToken cancellationToken)
    {
        using NpgsqlDataReader reader = await batch.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.NextResultAsync(cancellationToken).ConfigureAwait(false))
        {
        }
    }
}
