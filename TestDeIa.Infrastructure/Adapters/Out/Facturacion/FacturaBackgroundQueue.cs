using System.Threading.Channels;
using TestDeIa.Application.Modules.Facturacion.Ports.Out;

namespace TestDeIa.Infrastructure.Adapters.Out.Facturacion;

public sealed class FacturaBackgroundQueue : IFacturaBackgroundQueue
{
    // Señal en memoria solamente: el estado persistido de FacturaEntity es la fuente de verdad y el worker lo barre al reiniciar/recuperarse.
    private readonly Channel<Guid> channel = Channel.CreateBounded<Guid>(new BoundedChannelOptions(1024)
    {
        SingleReader = false,
        SingleWriter = false,
        AllowSynchronousContinuations = false,
        FullMode = BoundedChannelFullMode.DropWrite
    });

    public void Enqueue(Guid facturaId)
    {
        channel.Writer.TryWrite(facturaId);
    }

    public ValueTask<Guid> DequeueAsync(CancellationToken cancellationToken)
    {
        return channel.Reader.ReadAsync(cancellationToken);
    }
}
