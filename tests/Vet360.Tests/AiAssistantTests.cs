using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vet360.Web.Data;
using Vet360.Web.Authorization;
using Vet360.Web.Models.Entities;
using Vet360.Web.Services.AI;
using Xunit;

namespace Vet360.Tests;

public sealed class AiAssistantTests(IdentityWebApplicationFactory factory) : IClassFixture<IdentityWebApplicationFactory>
{
    [Fact] public async Task MissingApiKey_ReturnsConfigurationMessage() { using var h = Harness(); var r = await h.Service.ChatAsync("u", null, "Merhaba", default); Assert.False(r.Success); Assert.False(r.Configured); Assert.Equal("not_configured", r.ErrorCode); }
    [Fact] public async Task SuccessfulChat_ReturnsTurkishModelText() { using var h = Harness(Text("Size nasıl yardımcı olabilirim?")); var r = await h.Service.ChatAsync("u1", null, "Merhaba", default); Assert.True(r.Success); Assert.Contains("yardımcı", r.Message); }
    [Fact] public async Task FunctionCalling_InvokesMcpAndReturnsFinalText() { var mcp = new FakeMcp(); using var h = Harness(Call("uygun_saatler", new { veterinarianId=1,serviceId=2,date="2030-01-01" }), Text("10:00 uygundur."), mcp); var r=await h.Service.ChatAsync("u2",null,"Saat?",default); Assert.True(r.Success); Assert.Equal("uygun_saatler",Assert.Single(mcp.Calls)); }
    [Fact] public async Task VaccinationTool_DoesNotReceiveIdentityFromModel() { var mcp=new FakeMcp(); using var h=Harness(Call("asi_takvimi",new{petId=7}),Text("Aşı bilgisi."),mcp); await h.Service.ChatAsync("u3",null,"Aşı?",default); Assert.Equal("asi_takvimi",Assert.Single(mcp.Calls)); Assert.All(h.Handler.Bodies,body=>Assert.DoesNotContain("u3",body,StringComparison.Ordinal)); }
    [Fact] public async Task InvalidModelResponse_IsRejected() { using var h=Harness("{}"); var r=await h.Service.ChatAsync("u4",null,"Merhaba",default); Assert.False(r.Success); Assert.Equal("invalid_response",r.ErrorCode); }
    [Fact] public async Task GeminiHttpErrors_AreDistinguished()
    {
        var cases = new[]
        {
            (HttpStatusCode.BadRequest, "gemini_400"), (HttpStatusCode.Forbidden, "gemini_403"),
            (HttpStatusCode.NotFound, "gemini_404"), (HttpStatusCode.TooManyRequests, "gemini_429"),
            (HttpStatusCode.ServiceUnavailable, "gemini_503")
        };
        foreach (var (status, code) in cases)
        {
            using var h = Harness(Response(status, "{}"));
            var result = await h.Service.ChatAsync($"u-{(int)status}", null, "Merhaba", default);
            Assert.Equal(code, result.ErrorCode);
        }
    }
    [Fact] public async Task GeminiTimeout_IsHandled() { using var h=Harness(async ct=>{await Task.Delay(TimeSpan.FromSeconds(5),ct);return Response(HttpStatusCode.OK,"{}");},timeout:TimeSpan.FromMilliseconds(20)); var r=await h.Service.ChatAsync("u6",null,"Merhaba",default); Assert.Equal("timeout",r.ErrorCode); }
    [Fact] public async Task UnknownModelTool_IsRejectedWithoutMcpCall() { var mcp=new FakeMcp(); using var h=Harness(Call("delete_everything",new{}),mcp); var r=await h.Service.ChatAsync("u-tool",null,"x",default); Assert.Equal("invalid_tool",r.ErrorCode); Assert.Empty(mcp.Calls); }
    [Fact] public async Task ConversationHistory_IsIsolatedByUser() { using var h=Harness(Text("Bir"),Text("İki")); await h.Service.ChatAsync("owner-a","aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa","A mesajı",default); await h.Service.ChatAsync("owner-b","bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb","B mesajı",default); Assert.DoesNotContain("A mesajı",h.Handler.Bodies[1],StringComparison.Ordinal); }

    [Fact]
    public async Task FunctionCalling_PreservesThoughtSignatureAndSerializesToolResponse()
    {
        const string signature = "opaque-signature-value";
        var mcp = new FakeMcp();
        using var h = Harness(SignedCall("uygun_saatler", new { veterinarianId = 1, serviceId = 2, date = "2030-01-01" }, signature), Text("10:00 uygundur."), mcp);
        var result = await h.Service.ChatAsync("signed-tool-user", null, "Uygun saat?", default);
        Assert.True(result.Success);
        Assert.Contains($"\"thoughtSignature\":\"{signature}\"", h.Handler.Bodies[1], StringComparison.Ordinal);
        Assert.Contains("\"functionResponse\"", h.Handler.Bodies[1], StringComparison.Ordinal);
        Assert.Contains("\"success\":true", h.Handler.Bodies[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task MultiTurnChat_PreservesCompleteModelPartMetadataAndRoleOrder()
    {
        const string chatId = "cccccccccccccccccccccccccccccccc";
        const string signature = "text-turn-signature";
        using var h = Harness(SignedText("İlk yanıt", signature), Text("İkinci yanıt"));
        Assert.True((await h.Service.ChatAsync("multi-turn-user", chatId, "İlk mesaj", default)).Success);
        Assert.True((await h.Service.ChatAsync("multi-turn-user", chatId, "İkinci mesaj", default)).Success);
        using var body = JsonDocument.Parse(h.Handler.Bodies[1]);
        var contents = body.RootElement.GetProperty("contents");
        Assert.Equal(new[] { "user", "model", "user" }, contents.EnumerateArray().Select(x => x.GetProperty("role").GetString()));
        Assert.Equal(signature, contents[1].GetProperty("parts")[0].GetProperty("thoughtSignature").GetString());
    }

    [Fact]
    public async Task TwentyMessageConversation_TrimsOnlyCompleteTurns()
    {
        var clock = new TestTimeProvider(DateTimeOffset.Parse("2030-01-01T00:00:00Z"));
        var responses = Enumerable.Range(1, 20).Select(index => Response(HttpStatusCode.OK, SignedText($"Yanıt {index}", $"signature-{index}"))).ToArray();
        using var h = Harness(responses, timeProvider: clock);
        const string chatId = "dddddddddddddddddddddddddddddddd";
        for (var index = 1; index <= 20; index++)
        {
            Assert.True((await h.Service.ChatAsync("twenty-turn-user", chatId, $"Mesaj {index}", default)).Success);
            clock.Advance(TimeSpan.FromSeconds(7));
        }

        using var request = JsonDocument.Parse(h.Handler.Bodies[^1]);
        var contents = request.RootElement.GetProperty("contents").EnumerateArray().ToArray();
        Assert.True(contents.Length <= 23);
        Assert.Equal("user", contents[0].GetProperty("role").GetString());
        for (var index = 0; index < contents.Length; index++)
            Assert.Equal(index % 2 == 0 ? "user" : "model", contents[index].GetProperty("role").GetString());
    }

    [Fact]
    public async Task CombinedPetAndVaccinationQuery_ReturnsMatchedParallelToolResponses()
    {
        var mcp = new FakeMcp();
        using var h = Harness(SignedCalls(new[]
        {
            ("bilgi_katalogu", (object)new { }),
            ("asi_takvimi", (object)new { petId = 7 })
        }, "parallel-signature"), Text("Hayvan ve aşı bilgileri."), mcp);
        var result = await h.Service.ChatAsync("parallel-user", null, "Hayvanlarım ve aşıları?", default);
        Assert.True(result.Success);
        using var request = JsonDocument.Parse(h.Handler.Bodies[1]);
        var responses = request.RootElement.GetProperty("contents")[2].GetProperty("parts").EnumerateArray()
            .Select(part => part.GetProperty("functionResponse").GetProperty("name").GetString()).ToArray();
        Assert.Equal(new[] { "bilgi_katalogu", "asi_takvimi" }, responses);
    }

    [Fact]
    public async Task AvailabilityThenTimeOnlyBooking_ProducesOwnerBoundConfirmation()
    {
        var seeded = await SeedAsync(); var mcp = new FakeMcp();
        using var h = Harness(new[]
        {
            Response(HttpStatusCode.OK, SignedCall("uygun_saatler", new { veterinarianId = seeded.VetId, serviceId = seeded.ServiceId, date = "2030-01-07", petId = seeded.PetId }, "availability-signature")),
            Response(HttpStatusCode.OK, Text("10:30 uygundur.")),
            Response(HttpStatusCode.OK, SignedCall("randevu_olustur", new { petId = seeded.PetId, serviceId = seeded.ServiceId, veterinarianId = seeded.VetId, startTime = "2030-01-07T10:30:00+03:00" }, "booking-signature"))
        }, mcp);
        const string chatId = "eeeeeeeeeeeeeeeeeeeeeeeeeeeeeeee";
        Assert.True((await h.Service.ChatAsync(seeded.OwnerId, chatId, "Müsait saatler?", default)).Success);
        var booking = await h.Service.ChatAsync(seeded.OwnerId, chatId, "10.30 için randevu al", default);
        Assert.True(booking.Success); Assert.NotNull(booking.Confirmation); Assert.DoesNotContain("randevu_olustur", mcp.Calls);
    }

    [Fact]
    public async Task FailedApiTurn_IsRolledBackWithoutCorruptingHistory()
    {
        using var h = Harness(new[] { Response(HttpStatusCode.OK, Text("İlk yanıt")), Response(HttpStatusCode.BadRequest, "{}"), Response(HttpStatusCode.OK, Text("Son yanıt")) });
        const string chatId = "ffffffffffffffffffffffffffffffff";
        Assert.True((await h.Service.ChatAsync("rollback-user", chatId, "İlk mesaj", default)).Success);
        Assert.Equal("gemini_400", (await h.Service.ChatAsync("rollback-user", chatId, "Hatalı mesaj", default)).ErrorCode);
        Assert.True((await h.Service.ChatAsync("rollback-user", chatId, "Son mesaj", default)).Success);
        Assert.DoesNotContain("Hatalı mesaj", h.Handler.Bodies[2], StringComparison.Ordinal);
    }

    [Fact]
    public async Task BookingRequiresConfirmation_ThenIsSingleUseAndOwnerBound()
    {
        var seeded=await SeedAsync(); var mcp=new FakeMcp(); using var h=Harness(Call("randevu_olustur",new{petId=seeded.PetId,serviceId=seeded.ServiceId,veterinarianId=seeded.VetId,startTime="2030-01-07T10:00:00+03:00"}),mcp:mcp);
        var pending=await h.Service.ChatAsync(seeded.OwnerId,null,"Randevu",default); Assert.True(pending.Success); Assert.NotNull(pending.Confirmation); Assert.Empty(mcp.Calls);
        var denied=await h.Service.ConfirmAsync("other",pending.ChatId,pending.Confirmation!.ConfirmationId,default); Assert.False(denied.Success); Assert.Empty(mcp.Calls);
        var confirmed=await h.Service.ConfirmAsync(seeded.OwnerId,pending.ChatId,pending.Confirmation.ConfirmationId,default); Assert.True(confirmed.Success); Assert.Equal("randevu_olustur",Assert.Single(mcp.Calls));
        var reused=await h.Service.ConfirmAsync(seeded.OwnerId,pending.ChatId,pending.Confirmation.ConfirmationId,default); Assert.False(reused.Success); Assert.Equal("invalid_confirmation",reused.ErrorCode);
    }

    [Fact]
    public async Task BookingForAnotherOwnersPet_IsRejected()
    {
        var seeded=await SeedAsync(); using var h=Harness(Call("randevu_olustur",new{petId=seeded.PetId,serviceId=seeded.ServiceId,veterinarianId=seeded.VetId,startTime="2030-01-07T10:00:00+03:00"}));
        var result=await h.Service.ChatAsync("not-owner",null,"Randevu",default); Assert.False(result.Success); Assert.Equal("forbidden_booking",result.ErrorCode);
    }

    [Fact] public async Task AnonymousAssistantPage_IsNotAccessible() { using var client=factory.CreateClient(new WebApplicationFactoryClientOptions{AllowAutoRedirect=false}); var response=await client.GetAsync("/Assistant"); Assert.Equal(HttpStatusCode.Redirect,response.StatusCode); }
    [Fact] public async Task ResponsesContainBaselineSecurityHeaders() { using var client=factory.CreateClient(); var response=await client.GetAsync("/Account/Login"); Assert.Equal("nosniff",response.Headers.GetValues("X-Content-Type-Options").Single()); Assert.Equal("DENY",response.Headers.GetValues("X-Frame-Options").Single()); Assert.True(response.Headers.Contains("Permissions-Policy")); }
    [Fact] public async Task AnonymousMessageCannotBypassAuthorizationOrCsrf() { using var client=factory.CreateClient(new WebApplicationFactoryClientOptions{AllowAutoRedirect=false}); var response=await client.PostAsync("/Assistant/Message",new StringContent("{\"message\":\"x\"}",Encoding.UTF8,"application/json")); Assert.Equal(HttpStatusCode.Unauthorized,response.StatusCode); Assert.Null(response.Headers.Location); }
    [Fact] public async Task AuthenticatedMessageWithoutCsrf_IsRejected()
    {
        const string password="Vet360Ai!2026"; using var scope=factory.Services.CreateScope(); var users=scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email=$"ai-csrf-{Guid.NewGuid():N}@test.local"; var user=new ApplicationUser{UserName=email,Email=email,EmailConfirmed=true,FirstName="AI",LastName="Csrf"}; Assert.True((await users.CreateAsync(user,password)).Succeeded); Assert.True((await users.AddToRoleAsync(user,RoleNames.Member)).Succeeded);
        using var client=factory.CreateClient(new WebApplicationFactoryClientOptions{AllowAutoRedirect=false}); var page=await client.GetStringAsync("/Account/Login"); var token=Regex.Match(page,"name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        await client.PostAsync("/Account/Login",new FormUrlEncodedContent(new Dictionary<string,string>{{"Email",email},{"Password",password},{"__RequestVerificationToken",token}}));
        var response=await client.PostAsync("/Assistant/Message",new StringContent("{\"message\":\"x\"}",Encoding.UTF8,"application/json")); Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);
    }

    private HarnessState Harness(params string[] responses)=>Harness(responses.Select(x=>Response(HttpStatusCode.OK,x)).ToArray());
    private HarnessState Harness(FakeMcp mcp)=>Harness([],mcp:mcp);
    private HarnessState Harness(string first,FakeMcp mcp)=>Harness([Response(HttpStatusCode.OK,first)],mcp:mcp);
    private HarnessState Harness(string first,string second,FakeMcp mcp)=>Harness([Response(HttpStatusCode.OK,first),Response(HttpStatusCode.OK,second)],mcp:mcp);
    private HarnessState Harness(HttpResponseMessage response)=>Harness([response]);
    private HarnessState Harness(Func<CancellationToken,Task<HttpResponseMessage>> response,TimeSpan timeout)=>Harness([],handler:new FakeHandler(response),timeout:timeout);
    private HarnessState Harness(HttpResponseMessage[] responses,FakeMcp? mcp=null,FakeHandler? handler=null,TimeSpan? timeout=null,TimeProvider? timeProvider=null)
    {
        var scope=factory.Services.CreateScope(); handler??=new FakeHandler(responses); var client=new HttpClient(handler){BaseAddress=new("https://generativelanguage.googleapis.com/"),Timeout=timeout??TimeSpan.FromSeconds(2)};
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"Gemini:ApiKey",responses.Length==0&&handler.Bodies.Count==0?null:"fake-key"},{"Gemini:Model","gemini-test"}}).Build();
        if (timeout.HasValue) config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"Gemini:ApiKey","fake-key"},{"Gemini:Model","gemini-test"}}).Build();
        var service=new GeminiAssistantService(new FakeClients(client),config,mcp??new FakeMcp(),scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),new MemoryCache(new MemoryCacheOptions()),timeProvider); return new(scope,service,handler);
    }
    private async Task<(string OwnerId,int PetId,int ServiceId,int VetId)> SeedAsync()
    {
        using var scope=factory.Services.CreateScope(); var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var owner=new ApplicationUser{Id=Guid.NewGuid().ToString(),UserName=$"ai-{Guid.NewGuid():N}@test.local",Email=$"ai-{Guid.NewGuid():N}@test.local",FirstName="AI",LastName="Owner"}; var vetUser=new ApplicationUser{Id=Guid.NewGuid().ToString(),UserName=$"vet-{Guid.NewGuid():N}@test.local",Email=$"vet-{Guid.NewGuid():N}@test.local",FirstName="Ayşe",LastName="Vet"};
        db.Users.AddRange(owner,vetUser); var clinic=new Clinic{Name=$"AI Klinik {Guid.NewGuid():N}",Address="Test"}; db.Clinics.Add(clinic); await db.SaveChangesAsync();
        var pet=new Pet{OwnerId=owner.Id,Name="Boncuk",Species="Kedi",Breed="Tekir",BirthDate=new(2020,1,1),Weight=4}; var service=new Service{ClinicId=clinic.Id,Name="Muayene",DurationMinutes=30,Price=750,IsActive=true}; var vet=new Veterinarian{ClinicId=clinic.Id,ApplicationUserId=vetUser.Id,ProfessionalTitle="Veteriner",IsActive=true}; db.AddRange(pet,service,vet); await db.SaveChangesAsync(); db.VeterinarianServices.Add(new(){ServiceId=service.Id,VeterinarianId=vet.Id}); await db.SaveChangesAsync(); return(owner.Id,pet.Id,service.Id,vet.Id);
    }
    private static string Text(string text)=>JsonSerializer.Serialize(new{candidates=new[]{new{content=new{parts=new[]{new{text}}}}}});
    private static string SignedText(string text,string thoughtSignature)=>JsonSerializer.Serialize(new{candidates=new[]{new{content=new{role="model",parts=new[]{new{text,thoughtSignature}}}}}});
    private static string Call(string name,object args)=>JsonSerializer.Serialize(new{candidates=new[]{new{content=new{parts=new[]{new{functionCall=new{name,args}}}}}}});
    private static string SignedCall(string name,object args,string thoughtSignature)=>JsonSerializer.Serialize(new{candidates=new[]{new{content=new{role="model",parts=new[]{new{functionCall=new{name,args},thoughtSignature}}}}}});
    private static string SignedCalls(IEnumerable<(string Name,object Args)> calls,string thoughtSignature)=>JsonSerializer.Serialize(new{candidates=new[]{new{content=new{role="model",parts=calls.Select(call=>new{functionCall=new{name=call.Name,args=call.Args},thoughtSignature}).ToArray()}}}});
    private static HttpResponseMessage Response(HttpStatusCode status,string body)=>new(status){Content=new StringContent(body,Encoding.UTF8,"application/json")};
    private sealed record HarnessState(IServiceScope Scope,GeminiAssistantService Service,FakeHandler Handler):IDisposable{public void Dispose()=>Scope.Dispose();}
    private sealed class FakeClients(HttpClient client):IHttpClientFactory{public HttpClient CreateClient(string name)=>client;}
    private sealed class FakeMcp:IMcpClientService{public List<string> Calls{get;}=[];public Task<JsonElement> CallToolAsync(string name,object arguments,CancellationToken ct){Calls.Add(name);return Task.FromResult(JsonSerializer.SerializeToElement(new{success=true}));}}
    private sealed class FakeHandler:HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> responses=[]; private readonly Func<CancellationToken,Task<HttpResponseMessage>>? callback; public List<string>Bodies{get;}=[];
        public FakeHandler(IEnumerable<HttpResponseMessage> items){foreach(var item in items)responses.Enqueue(item);} public FakeHandler(Func<CancellationToken,Task<HttpResponseMessage>> callback)=>this.callback=callback;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct){Bodies.Add(await request.Content!.ReadAsStringAsync(ct));if(callback is not null)return await callback(ct);return responses.Dequeue();}
    }
    private sealed class TestTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset current = now;
        public override DateTimeOffset GetUtcNow() => current;
        public void Advance(TimeSpan duration) => current += duration;
    }
}
