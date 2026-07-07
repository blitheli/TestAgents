using System.ClientModel;
using System.ComponentModel;
using System.Net.Http;
using System.Text;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI;
using OpenAI.Chat;
using System.ClientModel.Primitives;

namespace TestAgents
{
    internal class Program
    {


        static async Task Main(string[] args)
        {
            //  读取EndPoint和ApiKey
            var secrets = new ConfigurationBuilder()
                .AddUserSecrets<Program>()
                .Build();
            var endPoint = secrets["EndPoint"]?? throw new InvalidOperationException("EndPoint is not configured.");
            var apiKey = secrets["ApiKey"]?? throw new InvalidOperationException("ApiKey is not configured.");

            // 1. 配置标准 OpenAIClient          
            var options = new OpenAIClientOptions
            {
                Endpoint = new Uri(endPoint)
            };
            var localClient = new OpenAIClient(new ApiKeyCredential(apiKey), options);

            // 2. 同样的方式无缝生成 Agent 
            AIAgent agent = localClient
                .GetChatClient("kimi-k2.6") // 指定你本地下载好的模型
                .AsAIAgent(
                    "You are a helpful AI Agent...",
                    "SpaceAgent",
                    "卫星轨道力学计算",
                    [AIFunctionFactory.Create(GetPeriod)]
                );


            // Execute Agent: Plan a Day Trip

            var result = await agent.RunAsync("请帮我计算900km高度的轨道周期,如果使用了工具计算，在结果中注明工具名称。");
            Console.WriteLine(result);
        }


        [Description("轨道半长轴(km)计算轨道周期(s)")]
        static double GetPeriod(double semiMajorAxis)
        {
            double gravitationalParameter= 3.986004418e5; // Earth's gravitational parameter in m^3/s^2
            // Calculate the orbital period using Kepler's Third Law
            // T = 2 * π * sqrt(a^3 / μ)
            return 2 * Math.PI * Math.Sqrt(Math.Pow(semiMajorAxis, 3) / gravitationalParameter);
        }

        private sealed class LoggingHandler : DelegatingHandler
        {
            public LoggingHandler(HttpMessageHandler innerHandler) : base(innerHandler)
            {
            }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Console.WriteLine($"[REQ] {request.Method} {request.RequestUri}");

                foreach (var header in request.Headers)
                {
                    if (!header.Key.Equals("Authorization", StringComparison.OrdinalIgnoreCase))
                    {
                        Console.WriteLine($"[REQ-H] {header.Key}: {string.Join(", ", header.Value)}");
                    }
                }

                if (request.Content is not null)
                {
                    var requestBytes = await request.Content.ReadAsByteArrayAsync(cancellationToken);
                    Console.WriteLine($"[REQ-BODY] {Encoding.UTF8.GetString(requestBytes)}");
                    request.Content = CloneContent(request.Content, requestBytes);
                }

                var response = await base.SendAsync(request, cancellationToken);

                Console.WriteLine($"[RES] {(int)response.StatusCode} {response.ReasonPhrase}");

                if (response.Content is not null)
                {
                    var responseBytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
                    Console.WriteLine($"[RES-BODY] {Encoding.UTF8.GetString(responseBytes)}");
                    response.Content = CloneContent(response.Content, responseBytes);
                }

                return response;
            }

            private static HttpContent CloneContent(HttpContent source, byte[] contentBytes)
            {
                var clone = new ByteArrayContent(contentBytes);

                foreach (var header in source.Headers)
                {
                    clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
                }

                return clone;
            }
        }
    }
}
