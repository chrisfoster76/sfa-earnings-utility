using SFA.DAS.CommitmentsV2.Messages.Events;
using SFA.DAS.CommitmentsV2.Types;

namespace EarningsUtility.UI.Approvals;

public static class ApprovalEventBuilder
{
    private static readonly DateTime DefaultStartDate = new(2025, 8, 1);
    private static readonly DateTime DefaultEndDate = new(2026, 7, 31);
    private static readonly DateTime DefaultDateOfBirth = new(2005, 1, 14);

    public static ApprenticeshipCreatedEvent Build(ApprovalRequest request)
    {
        var startDate = request.StartDate ?? DefaultStartDate;
        var endDate = request.StartDate?.AddYears(1) ?? DefaultEndDate;

        return new ApprenticeshipCreatedEvent
        {
            LearningType = request.LearningType,
            ApprenticeshipId = request.ApprenticeshipId,
            ApprenticeshipEmployerTypeOnApproval = request.EmployerType,
            TransferSenderId = request.TransferSenderId,
            ApprenticeshipHashedId = "XYZ123",
            Uln = request.Uln,
            ProviderId = request.Ukprn,
            DateOfBirth = request.DateOfBirth ?? DefaultDateOfBirth,
            FirstName = "John",
            LastName = "Smith",
            IsOnFlexiPaymentPilot = true,
            ActualStartDate = startDate,
            StartDate = startDate,
            EndDate = endDate,
            TrainingCode = request.TrainingCode,
            TrainingCourseVersion = "",
            TrainingCourseOption = "",
            TrainingType = ProgrammeType.Standard,
            LegalEntityName = "Mega Corp",
            AccountLegalEntityId = 456,
            AccountId = request.EmployerAccountId,
            PriceEpisodes = new PriceEpisode[]
            {
                new PriceEpisode
                {
                    Cost = 30000,
                    EndPointAssessmentPrice = 5000,
                    TrainingPrice = 25000,
                    FromDate = startDate,
                    ToDate = endDate,
                }
            }
        };
    }
}
