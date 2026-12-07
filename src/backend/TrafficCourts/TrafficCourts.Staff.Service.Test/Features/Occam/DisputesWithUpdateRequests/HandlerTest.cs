using System.Collections.Generic;
using TrafficCourts.Domain.Enums;
using TrafficCourts.Domain.Models;
using TrafficCourts.Staff.Service.Features.Occam.DisputesWithUpdateRequests;
using Xunit;

namespace TrafficCourts.Staff.Service.Test.Features.Occam.DisputesWithUpdateRequests;

public class HandlerTest
{
    private static FileMetadata File(UploadedDocumentType type, DocumentSource source = DocumentSource.Citizen, DisputeUpdateRequestStatus reviewStatus = DisputeUpdateRequestStatus.PENDING) => new()
    {
        DocumentType = type.GetDescription(),
        DocumentSource = source,
        StaffReviewStatus = reviewStatus.ToString(),
    };

    [Fact]
    public void NoFiles_NoFlags()
    {
        var (hasAdjournment, hasWrittenReasons) = Handler.GetPendingUpdateRequestDocuments([]);

        Assert.False(hasAdjournment);
        Assert.False(hasWrittenReasons);
    }

    [Theory]
    [InlineData(UploadedDocumentType.Adjournment, true, false)]
    [InlineData(UploadedDocumentType.WrittenReasons, false, true)]
    [InlineData(UploadedDocumentType.Other, false, false)]
    [InlineData(UploadedDocumentType.CertifiedExtract, false, false)]
    public void PendingCitizenFile_FlagsItsType(UploadedDocumentType type, bool expectedAdjournment, bool expectedWrittenReasons)
    {
        var (hasAdjournment, hasWrittenReasons) = Handler.GetPendingUpdateRequestDocuments([File(type)]);

        Assert.Equal(expectedAdjournment, hasAdjournment);
        Assert.Equal(expectedWrittenReasons, hasWrittenReasons);
    }

    [Fact]
    public void PendingCitizenFilesOfBothTypes_FlagsBoth()
    {
        var files = new List<FileMetadata> { File(UploadedDocumentType.Adjournment), File(UploadedDocumentType.WrittenReasons) };

        var (hasAdjournment, hasWrittenReasons) = Handler.GetPendingUpdateRequestDocuments(files);

        Assert.True(hasAdjournment);
        Assert.True(hasWrittenReasons);
    }

    [Fact]
    public void AcceptedCitizenFiles_AreNotOnThePendingUpdate()
    {
        var files = new List<FileMetadata>
        {
            File(UploadedDocumentType.Adjournment, reviewStatus: DisputeUpdateRequestStatus.ACCEPTED),
            File(UploadedDocumentType.WrittenReasons, reviewStatus: DisputeUpdateRequestStatus.ACCEPTED),
        };

        var (hasAdjournment, hasWrittenReasons) = Handler.GetPendingUpdateRequestDocuments(files);

        Assert.False(hasAdjournment);
        Assert.False(hasWrittenReasons);
    }

    [Fact]
    public void StaffFiles_AreNotOnTheUpdateRequest()
    {
        var files = new List<FileMetadata>
        {
            File(UploadedDocumentType.Adjournment, source: DocumentSource.Staff),
            File(UploadedDocumentType.WrittenReasons, source: DocumentSource.Staff),
        };

        var (hasAdjournment, hasWrittenReasons) = Handler.GetPendingUpdateRequestDocuments(files);

        Assert.False(hasAdjournment);
        Assert.False(hasWrittenReasons);
    }
}
