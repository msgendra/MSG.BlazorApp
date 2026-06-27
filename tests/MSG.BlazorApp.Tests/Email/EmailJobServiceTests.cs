using System.Linq.Expressions;
using Moq;
using MSG.BlazorApp.Application.Interfaces;
using MSG.BlazorApp.Infrastructure.Email;

namespace MSG.BlazorApp.Tests.Email;

public class EmailJobServiceTests
{
    private readonly Mock<IBackgroundJobService> _jobs = new();
    private readonly EmailJobService _sut;

    public EmailJobServiceTests()
    {
        _sut = new EmailJobService(_jobs.Object);
    }

    [Fact]
    public void EnqueueWelcomeEmail_EnqueuesOnBackgroundJobService()
    {
        _jobs.Setup(j => j.Enqueue<EmailSendJob>(It.IsAny<Expression<Func<EmailSendJob, Task>>>()))
             .Returns("job-1");

        _sut.EnqueueWelcomeEmail("to@test.com", "John", "es", "https://localhost/reset-password?email=x&token=y");

        _jobs.Verify(j => j.Enqueue<EmailSendJob>(It.IsAny<Expression<Func<EmailSendJob, Task>>>()), Times.Once);
    }

    [Fact]
    public void EnqueuePasswordResetEmail_EnqueuesOnBackgroundJobService()
    {
        _jobs.Setup(j => j.Enqueue<EmailSendJob>(It.IsAny<Expression<Func<EmailSendJob, Task>>>()))
             .Returns("job-2");

        _sut.EnqueuePasswordResetEmail("to@test.com", "John", "https://reset", "en-US");

        _jobs.Verify(j => j.Enqueue<EmailSendJob>(It.IsAny<Expression<Func<EmailSendJob, Task>>>()), Times.Once);
    }

    [Fact]
    public void EnqueueEmailConfirmationEmail_EnqueuesOnBackgroundJobService()
    {
        _jobs.Setup(j => j.Enqueue<EmailSendJob>(It.IsAny<Expression<Func<EmailSendJob, Task>>>()))
             .Returns("job-3");

        _sut.EnqueueEmailConfirmationEmail("to@test.com", "John", "https://confirm", "es");

        _jobs.Verify(j => j.Enqueue<EmailSendJob>(It.IsAny<Expression<Func<EmailSendJob, Task>>>()), Times.Once);
    }

    [Fact]
    public void EnqueueGenericEmail_EnqueuesOnBackgroundJobService()
    {
        _jobs.Setup(j => j.Enqueue<EmailSendJob>(It.IsAny<Expression<Func<EmailSendJob, Task>>>()))
             .Returns("job-4");

        _sut.EnqueueGenericEmail("to@test.com", "Subject", "Title", "Body", "es");

        _jobs.Verify(j => j.Enqueue<EmailSendJob>(It.IsAny<Expression<Func<EmailSendJob, Task>>>()), Times.Once);
    }
}
