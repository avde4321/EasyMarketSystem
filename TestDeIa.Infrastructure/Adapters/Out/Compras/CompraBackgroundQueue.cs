using System.Threading.Channels;
using TestDeIa.Application.Modules.Compras.Ports.Out;

namespace TestDeIa.Infrastructure.Adapters.Out.Compras;

public sealed class CompraBackgroundQueue : ICompraBackgroundQueue
{
    // Señal en memoria solamente: CompraEntity retiene estado, reintentos y lease; el worker lo barre al reiniciar/recuperarse.
    private readonly Channel<Guid> channel = Channel.CreateBounded<Guid>(new BoundedChannelOptions(1024)
    {
        SingleReader = false,
        SingleWriter = false,
        AllowSynchronousContinuations = false,
        FullMode = BoundedChannelFullMode.DropWrite
    });

    public void Enqueue(Guid compraId)
    {
        channel.Writer.TryWrite(compraId);
    }

    public ValueTask<Guid> DequeueAsync(CancellationToken cancellationToken)
    {
        return channel.Reader.ReadAsync(cancellationToken);
    }
}
