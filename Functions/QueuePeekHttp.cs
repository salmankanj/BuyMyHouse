using System.Net;
using Azure.Storage.Queues;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

public sealed class QueuePeekHttp
{
    private readonly QueueServiceClient _svc;
    private readonly string _queueName;

    public QueuePeekHttp(QueueServiceClient svc, IConfiguration cfg)
    {
        _svc = svc;
        _queueName = cfg["Messaging:QueueName"] ?? "emails";
    }

    [Function("QueuePeekHttp")]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "debug/queue/peek")] HttpRequestData req,
        FunctionContext ctx)
    {
        var log = ctx.GetLogger("QueuePeekHttp");

        var queue = _svc.GetQueueClient(_queueName);
        await queue.CreateIfNotExistsAsync();

        var props = await queue.GetPropertiesAsync();
        var approx = props.Value.ApproximateMessagesCount;

        var peeked = await queue.PeekMessagesAsync(maxMessages: 1);

        var body = new
        {
            queue = _queueName,
            approximateMessages = approx,
            head = peeked.Value.Length == 0
                ? null
                : new { base64 = peeked.Value[0].MessageText }
        };

        var ok = req.CreateResponse(HttpStatusCode.OK);
        await ok.WriteAsJsonAsync(body);
        log.LogInformation("Queue {q} approx {n}", _queueName, approx);
        return ok;
    }
}
