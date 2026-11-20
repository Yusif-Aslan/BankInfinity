// src/BankInfinity.Infrastructure/Messaging/RabbitMq/RabbitMqEventPublisher.cs
using System.Text;
using System.Text.Json;
using BankInfinity.Application.Common.Exceptions;
using BankInfinity.Application.Common.Interfaces.Messaging;
using BankInfinity.Application.Common.Messaging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace BankInfinity.Infrastructure.Messaging.RabbitMq;

/// <summary>Persistent messages with publisher confirms; propagates CorrelationId/EventId as AMQP headers.</summary>
public sealed class RabbitMqEventPublisher(
    RabbitMqConnectionProvider connectionProvider,
    IOptions<RabbitMqOptions> options)
    : IEventPublisher
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken cancellationToken = default)
        where TEvent : IntegrationEvent
    {
        try
        {
            var connection = await connectionProvider.GetConnectionAsync(cancellationToken).ConfigureAwait(false);

            // Publisher confirms (v7 API): enabled via CreateChannelOptions rather than the
            // old IModel.ConfirmSelect() call. Awaiting BasicPublishAsync on a confirm-enabled
            // channel does not return until the broker has acknowledged the message.
            var channelOptions = new CreateChannelOptions(
                publisherConfirmationsEnabled: true,
                publisherConfirmationTrackingEnabled: true);

            await using var channel = await connection.CreateChannelAsync(channelOptions, cancellationToken).ConfigureAwait(false);

            var body = JsonSerializer.SerializeToUtf8Bytes(integrationEvent, SerializerOptions);

            var properties = new BasicProperties
            {
                Persistent = true,
                MessageId = integrationEvent.EventId.ToString(),
                ContentType = "application/json",
                Headers = new Dictionary<string, object?>
                {
                    ["CorrelationId"] = Encoding.UTF8.GetBytes(integrationEvent.CorrelationId),
                    ["EventId"] = Encoding.UTF8.GetBytes(integrationEvent.EventId.ToString())
                }
            };

            await channel.BasicPublishAsync(
                    options.Value.ExchangeName,
                    integrationEvent.EventType,
                    mandatory: false,
                    properties,
                    body,
                    cancellationToken)
                .ConfigureAwait(false);

            await channel.CloseAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is BrokerUnreachableException or AlreadyClosedException or OperationInterruptedException)
        {
            throw new ExternalServiceException("RabbitMQ", $"Failed to publish {typeof(TEvent).Name}.", ex);
        }
    }
}
