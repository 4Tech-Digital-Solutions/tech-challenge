using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Desafio.Api.Tests;

public sealed class ContadorDeConsultas : DbCommandInterceptor
{
    private int _total;
    public int Total => Volatile.Read(ref _total);
    public void Reiniciar() => Interlocked.Exchange(ref _total, 0);

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData,
        InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _total);
        return ValueTask.FromResult(result);
    }
}
