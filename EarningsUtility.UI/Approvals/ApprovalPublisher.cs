using NServiceBus;
using SFA.DAS.CommitmentsV2.Messages.Events;

namespace EarningsUtility.UI.Approvals;

public static class ApprovalPublisher
{
    public static async Task Publish(IEndpointInstance endpointInstance, ApprovalRequest request)
    {
        var eventMessage = ApprovalEventBuilder.Build(request);
        await endpointInstance.Publish(eventMessage).ConfigureAwait(false);

        var typeLabel = request.LearningType == LearningType.Apprenticeship ? "Apprenticeship" : "Short Course";
        ConsoleWriter.WriteColor($"{typeLabel} Approval sent for ULN {request.Uln} (Employer Account ID: {request.EmployerAccountId}).", ConsoleColor.Green);
    }

    public static async Task PublishLegacyApprenticeship(IEndpointInstance endpointInstance, ApprovalRequest request)
    {
        var eventMessage = ApprovalEventBuilder.Build(request);
        await endpointInstance.Publish(eventMessage).ConfigureAwait(false);

        ConsoleWriter.WriteColor($"Legacy apprenticeship approval sent for ULN {request.Uln} (Employer Account ID: {request.EmployerAccountId}, {request.EmployerType}, start {eventMessage.StartDate:yyyy-MM-dd}, date of birth {eventMessage.DateOfBirth:yyyy-MM-dd}).", ConsoleColor.Green);
    }
}
