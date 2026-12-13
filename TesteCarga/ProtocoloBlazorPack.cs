using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Protocol;

namespace Campeonatos.TesteCarga;

// O Blazor fala com o navegador pelo protocolo "blazorpack", que é o MessagePack do
// SignalR com outro nome. Aqui usamos o MessagePack oficial com esse nome.
//
// Detalhe: não sabemos de antemão quantos argumentos o servidor manda em cada chamada
// (pode mudar entre versões do .NET). Então lemos cada mensagem tentando 2, 5, 6... argumentos
// do tipo "object" até encaixar. Assim o teste não quebra se a versão mudar um detalhe.
internal sealed class ProtocoloBlazorPack : IHubProtocol
{
    private static readonly int[] Aridades = { 2, 5, 6, 1, 4, 3, 0, 7, 8, 9, 10 };

    private readonly MessagePackHubProtocol _mp = new();

    public string Name => "blazorpack";
    public int Version => _mp.Version;
    public TransferFormat TransferFormat => TransferFormat.Binary;

    public bool IsVersionSupported(int version) => _mp.IsVersionSupported(version);

    public void WriteMessage(HubMessage message, IBufferWriter<byte> output) => _mp.WriteMessage(message, output);

    public ReadOnlyMemory<byte> GetMessageBytes(HubMessage message) => _mp.GetMessageBytes(message);

    public bool TryParseMessage(ref ReadOnlySequence<byte> input, IInvocationBinder binder, [NotNullWhen(true)] out HubMessage? message)
    {
        var original = input;
        foreach (var aridade in Aridades)
        {
            var tentativa = original;
            if (!_mp.TryParseMessage(ref tentativa, new BinderFlexivel(binder, aridade), out message))
            {
                message = null;
                return false; // mensagem incompleta: espera chegar o resto
            }

            if (message is InvocationBindingFailureMessage)
                continue;

            input = tentativa;
            return true;
        }

        return _mp.TryParseMessage(ref input, binder, out message);
    }

    private sealed class BinderFlexivel : IInvocationBinder
    {
        private static readonly Type[][] Tipos =
            Enumerable.Range(0, 11).Select(n => Enumerable.Repeat(typeof(object), n).ToArray()).ToArray();

        private readonly IInvocationBinder _interno;
        private readonly Type[] _tipos;

        public BinderFlexivel(IInvocationBinder interno, int aridade)
        {
            _interno = interno;
            _tipos = Tipos[aridade];
        }

        public IReadOnlyList<Type> GetParameterTypes(string methodName) => _tipos;
        public Type GetReturnType(string invocationId) => _interno.GetReturnType(invocationId);
        public Type GetStreamItemType(string streamId) => _interno.GetStreamItemType(streamId);
    }
}
