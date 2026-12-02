using System.Net;
using System.Net.Http;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using TecNM.Residency.Common;
using TecNM.Residency.Students;

namespace RTecNM_V2_Backend.Tests;

public class ExternalRequirementsServiceTests
{
    private static AppDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(handler(request));
    }

    [Fact]
    public async Task SyncStudentRequirements_UpdatesFromB2BApiWithBearerKey_AndPreservesFallbackOnError()
    {
        using var db = CreateDb();
        var reqSoc = new EligibilityRequirement { Code = "SOCIAL_SERVICE", Name = "Servicio Social", IsActive = true };
        var reqComp = new EligibilityRequirement { Code = "COMPLEMENTARY_ACTIVITIES", Name = "Complementarias", IsActive = true };
        db.EligibilityRequirements.AddRange(reqSoc, reqComp);

        var student = new Student
        {
            Email = "20680123@monclova.tecnm.mx",
            ControlNumber = "20680123",
            FirstName = "Ana",
            LastName = "García",
            CareerId = 1,
            IsActive = true
        };
        db.Students.Add(student);
        await db.SaveChangesAsync();

        db.StudentRequirementStatuses.Add(new StudentRequirementStatus
        {
            StudentId = student.Id,
            RequirementId = reqComp.Id,
            IsMet = true,
            Source = "excel",
            IsActive = true
        });
        await db.SaveChangesAsync();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ExternalModules:SocialService:BaseUrl"] = "https://servicio-social.internal/api/status",
                ["ExternalModules:SocialService:ApiKey"] = "secret-ss-key",
                ["ExternalModules:ComplementaryActivities:BaseUrl"] = "https://complementarias.internal/api/status",
                ["ExternalModules:ComplementaryActivities:ApiKey"] = "secret-comp-key"
            })
            .Build();

        var handler = new StubHttpMessageHandler(req =>
        {
            Assert.Equal("Bearer", req.Headers.Authorization?.Scheme);
            if (req.RequestUri!.Host == "servicio-social.internal")
            {
                Assert.Equal("secret-ss-key", req.Headers.Authorization?.Parameter);
                Assert.Contains("controlNumber=20680123", req.RequestUri.Query);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"met\":true}", Encoding.UTF8, "application/json")
                };
            }
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        });

        var factoryMock = new Mock<IHttpClientFactory>();
        factoryMock.Setup(f => f.CreateClient("ExternalModules")).Returns(new HttpClient(handler));

        var repository = new StudentRepository(db, Mock.Of<ICurrentUserService>());
        var service = new ExternalRequirementsService(repository, config, factoryMock.Object, Mock.Of<ILogger<ExternalRequirementsService>>());
        var result = await service.SyncStudentRequirementsAsync(student.Id);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Data!.UpdatedFromExternalApi);

        var socStatus = result.Data.Requirements.First(r => r.Code == "SOCIAL_SERVICE");
        Assert.True(socStatus.IsMet);
        Assert.Equal("external_api", socStatus.Source);

        // El módulo caído conserva el estado previo de Excel
        var compStatus = result.Data.Requirements.First(r => r.Code == "COMPLEMENTARY_ACTIVITIES");
        Assert.True(compStatus.IsMet);
        Assert.Equal("excel", compStatus.Source);
    }
}
