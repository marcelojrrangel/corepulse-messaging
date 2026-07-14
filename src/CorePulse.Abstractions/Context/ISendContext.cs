using System;
using System.Threading;
using CorePulse.Contracts;
using CorePulse.Primitives;
using CorePulse.Transports;

namespace CorePulse.Context
{
    /// <summary>
    /// Contexto de envio (comando/request). Permite configurar reply-to e headers mutáveis
    /// antes do transporte.
    /// </summary>
    /// <typeparam name="T">Tipo da mensagem (command ou request).</typeparam>
    public interface ISendContext<out T> : IContextBase where T : Message
    {
        /// <summary>Mensagem a ser enviada.</summary>
        T Message { get; }

        /// <summary>Nome do endpoint onde a resposta deve ser entregue (request/reply).</summary>
        EndpointSpec? ReplyTo { get; set; }

        /// <summary>Endpoint de destino (command queue).</summary>
        EndpointSpec Destination { get; }

        /// <summary>Adiciona ou sobrescreve um cabeçalho neste contexto antes do envio.</summary>
        void SetHeader(string key, string value);
    }
}