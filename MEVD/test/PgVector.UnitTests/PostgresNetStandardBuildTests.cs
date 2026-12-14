// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Xunit;

namespace PgVector.UnitTests;

public class PostgresNetStandardBuildTests
{
    // Npgsql's .NET Standard build defines these types itself, while its .NET 8+ build uses the ones in
    // System.Data.Common without forwarding them. .NET 8 and 9 apps load our .NET Standard build, so any member
    // reference to these types resolved in the Npgsql assembly fails there with a TypeLoadException.
    private static readonly string[] s_npgsqlPolyfills = ["DbDataSource", "DbBatch", "DbBatchCommand", "DbBatchCommandCollection"];

    [Fact]
    public void NetStandardBuildDoesNotUseNpgsqlCopiesOfSystemDataCommonTypes()
    {
        var path = typeof(PostgresNetStandardBuildTests).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(a => a.Key == "PgVectorNetStandardAssembly").Value!;
        Assert.True(File.Exists(path), $"The .NET Standard build was not found at {path}");

        using var stream = File.OpenRead(path);
        using var peReader = new PEReader(stream);
        var reader = peReader.GetMetadataReader();

        var offending = new List<string>();
        foreach (var handle in reader.TypeReferences)
        {
            var typeRef = reader.GetTypeReference(handle);
            if (typeRef.ResolutionScope.Kind != HandleKind.AssemblyReference
                || reader.GetString(typeRef.Namespace) != "System.Data.Common"
                || !s_npgsqlPolyfills.Contains(reader.GetString(typeRef.Name)))
            {
                continue;
            }

            var assemblyName = reader.GetString(reader.GetAssemblyReference((AssemblyReferenceHandle)typeRef.ResolutionScope).Name);
            if (assemblyName != "Npgsql")
            {
                continue;
            }

            foreach (var memberHandle in reader.MemberReferences)
            {
                var member = reader.GetMemberReference(memberHandle);
                if (member.Parent.Kind == HandleKind.TypeReference && (TypeReferenceHandle)member.Parent == handle)
                {
                    offending.Add($"{reader.GetString(typeRef.Name)}.{reader.GetString(member.Name)}");
                }
            }
        }

        Assert.True(offending.Count == 0, "The .NET Standard build calls members declared on Npgsql's own copies of System.Data.Common types, which fail to load on .NET 8 and 9: " + string.Join(", ", offending));
    }
}
