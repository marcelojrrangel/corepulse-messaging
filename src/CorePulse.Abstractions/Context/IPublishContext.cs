using System;
using System.Threading;
using CorePulse.Contracts;
using CorePulse.Primitives;
using CorePulse.Transports;

namespace CorePulse.Context
{
    /// <summary>
    /// Contexto de publicação de uma mensagem (evento/comando).
    /// Headers são mutáveis neste contexto (filtros/produtores podem adicionar headers antes do transporte).
    /// </summary>
    /// <typeparam name="T">Tipo da mensagem a ser publicada.</typeparam>
    public interface IPublishContext<out T> : IContextBase where T : Message
    {
        /// <summary>Mensagem a ser publicada.</summary>
        T Message { get; }

        /// <summary>Destinação pretendida (pode diferir do Endpoint atual antes do roteamento final).</summary>
        EndpointSpec Destination { get; }

        /// <summary>Adiciona ou sobrescreve um cabeçalho neste contexto antes da publicação.</summary>
        void SetHeader(string key, string value);
    }
}