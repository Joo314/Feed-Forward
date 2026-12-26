using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using FeedForward.BLL.Helpers;
using FeedForward.DAL.Enums;
using FeedForward.DAL.External.Ai;
using Microsoft.Extensions.Logging.Abstractions;

namespace FeedForward.Tests.Services;

// The backend and ai_service/contract agree: the same prices, the same JSON.
public class AiContractTests
{
    private static readonly AiSettings Settings = new() { BaseUrl = "http://ai.test/", ApiKey = "test-key-for-automated-tests" };

    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "contract", file));

    private static decimal Num(JsonNode node, string name) => decimal.Parse(node[name]!.GetValue<string>(), CultureInfo.InvariantCulture);

    [Fact]
    public void One_order_price_matches_all_200_cases()
    {
        var cases = JsonNode.Parse(Read("price_test_vectors.json"))!.AsArray();
        Assert.Equal(200, cases.Count);
        foreach (var c in cases)
        {
            var price = PricingCalculator.Calculate(Num(c!, "mealsTotal"), Num(c!, "deliveryPercent"), Num(c!, "platformPercent"),
                Num(c!, "gatewayPercent"), Num(c!, "gatewayFixed"));
            Assert.Equal((Num(c!, "deliveryShare"), Num(c!, "platformShare"), Num(c!, "gatewayFee"), Num(c!, "total")),
                (price.DeliveryShare, price.PlatformShare, price.GatewayFee, price.TotalAmount));
        }
    }

    [Fact]
    public void Plan_price_by_distance_matches_all_200_cases()
    {
        var cases = JsonNode.Parse(Read("plan_price_distance_test_vectors.json"))!.AsArray();
        Assert.Equal(200, cases.Count);
        foreach (var c in cases)
        {
            var children = c!["children"]!.AsArray();
            var plan = PricingCalculator.CalculatePlan(
                children.Select(x => new PlanPart(x!["restaurantId"]!.GetValue<int>(), Num(x, "mealsTotal"), Num(x, "deliveryFee"))),
                Num(c, "platformPercent"), Num(c, "gatewayPercent"), Num(c, "gatewayFixed"));

            Assert.Equal((Num(c, "subtotal"), Num(c, "gatewayFee"), Num(c, "total")), (plan.Subtotal, plan.GatewayFee, plan.TotalAmount));
            foreach (var x in children)
            {
                var child = plan.Children[x!["restaurantId"]!.GetValue<int>()];
                Assert.Equal((Num(x, "deliveryShare"), Num(x, "platformShare"), Num(x, "subtotal"), Num(x, "gatewayFeeShare"), Num(x, "total")),
                    (child.DeliveryShare, child.PlatformShare, child.Subtotal, child.GatewayFee, child.TotalAmount));
            }
        }
    }

    [Fact]
    public async Task Requests_have_only_the_fields_of_the_contract_and_answers_are_read()
    {
        var at = DateTimeOffset.UtcNow;
        var meals = new[] { new AiMeal(11, 1, 40m, 10, at, at.AddHours(3)) };
        var fees = new AiFees(0m, 0m, 2.75m, 3m);

        var handler = new StubHandler(Read("recommendations_response.json"));
        var offers = await new AiRecommendationClient(new HttpClient(handler), Settings, NullLogger<AiRecommendationClient>.Instance).RecommendAsync(
            new AiRecommendationRequest("example-1", at, 500m, 10, 30m, 31m, new[] { new AiRecommendationRestaurant(1, 30m, 31m, 4, 25m) }, meals, fees,
                new AiRecommendationSettings(.5m, .3m, .2m, .3m, 10m, 45, 15, 240, .02m, 5)));
        Assert.Equal(457.44m, offers!.Offers[0].Total);
        Assert.Equal("http://ai.test/recommendations", handler.Url);
        Assert.Equal(Settings.ApiKey, handler.Key);
        AssertSameFields(Read("recommendations_request.json"), handler.Body, "deliveryFee");

        handler = new StubHandler(Read("optimize_response.json"));
        var plan = await new AiOptimizationClient(new HttpClient(handler), Settings, NullLogger<AiOptimizationClient>.Instance).OptimizeAsync(
            new AiPlanRequest("plan-example-1", at, 700m, 15, 3, 2000, new[] { new AiPlanRestaurant(1, 25m) }, meals, fees, new AiPlanSettings(45, 15)));
        Assert.Equal(645.76m, plan!.Total);
        Assert.Equal(2, plan.Allocations.Count);
        AssertSameFields(Read("optimize_request.json"), handler.Body);
    }

    [Fact]
    public async Task Photo_answer_is_read_and_a_contradicting_one_is_refused()
    {
        var example = Read("proof_verify_response.json");
        var check = await Verify(new StubHandler(example));
        Assert.Equal(ProofCheckStatus.Retake, check!.Status);
        Assert.True(check.ShowsFace);

        // "accept" with a reason would pay the provider for a photo the AI had a problem with.
        Assert.Null(await Verify(new StubHandler(example.Replace("\"retake\"", "\"accept\""))));
        Assert.Null(await Verify(new StubHandler(example.Replace("\"retake\"", "\"maybe\""))));
        Assert.Null(await Verify(new StubHandler(example.Replace("dde81d1ef9c4e3c3", "xyz"))));
    }

    [Fact]
    public async Task Errors_and_timeouts_give_no_answer_instead_of_an_exception()
    {
        Assert.Null(await Verify(new StubHandler("{\"detail\":\"Invalid API key\"}", HttpStatusCode.Unauthorized)));
        Assert.Null(await Verify(new StubHandler("not json")));
        Assert.Null(await Verify(new StubHandler("{}", delay: TimeSpan.FromSeconds(5)), TimeSpan.FromMilliseconds(100)));
        var unused = new StubHandler("{}");
        Assert.Null(await new AiProofClient(new HttpClient(unused), new AiSettings(), NullLogger<AiProofClient>.Instance).VerifyAsync(new byte[] { 1 }, Array.Empty<string>()));
        Assert.Null(unused.Url);
    }

    private static Task<AiProofResult?> Verify(StubHandler handler, TimeSpan? timeout = null) =>
        new AiProofClient(new HttpClient(handler) { Timeout = timeout ?? TimeSpan.FromSeconds(5) }, Settings, NullLogger<AiProofClient>.Instance)
            .VerifyAsync(new byte[] { 1, 2, 3 }, new[] { "dde81d1ef9c4e3c3" });

    // Same field names at every level (the AI answers 422 to an unknown one).
    private static void AssertSameFields(string expected, string actual, params string[] alsoAllowed)
    {
        static SortedSet<string> Fields(JsonNode? node, string path, SortedSet<string> into)
        {
            if (node is JsonObject o)
                foreach (var (name, value) in o)
                {
                    into.Add($"{path}/{name}");
                    Fields(value, $"{path}/{name}", into);
                }
            else if (node is JsonArray a)
                foreach (var item in a)
                    Fields(item, path, into);
            return into;
        }
        var sent = Fields(JsonNode.Parse(actual), "", new());
        sent.RemoveWhere(f => alsoAllowed.Any(x => f.EndsWith("/" + x)));
        Assert.Equal(Fields(JsonNode.Parse(expected), "", new()), sent);
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly string _answer;
        private readonly HttpStatusCode _status;
        private readonly TimeSpan _delay;

        public StubHandler(string answer, HttpStatusCode status = HttpStatusCode.OK, TimeSpan delay = default) => (_answer, _status, _delay) = (answer, status, delay);

        public string? Url { get; private set; }
        public string? Key { get; private set; }
        public string Body { get; private set; } = string.Empty;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Url = request.RequestUri!.ToString();
            Key = request.Headers.GetValues("X-API-Key").Single();
            Body = request.Content == null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            await Task.Delay(_delay, cancellationToken);
            return new HttpResponseMessage(_status) { Content = new StringContent(_answer) };
        }
    }
}
