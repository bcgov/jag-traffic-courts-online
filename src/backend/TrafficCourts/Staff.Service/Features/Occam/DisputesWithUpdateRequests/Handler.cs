using MediatR;
using System.Globalization;
using System.Text;
using TrafficCourts.Domain.Models;
using TrafficCourts.Domain.Enums;
using TrafficCourts.OrdsDataService.Occam;
using TrafficCourts.Staff.Service.Services;

namespace TrafficCourts.Staff.Service.Features.Occam.DisputesWithUpdateRequests;

public class Handler : IRequestHandler<Request, Response>
{
    private readonly IOccamDisputeWithUpdateRequestRepository _repository;
    private readonly AssignmentTimeouts _assignmentTimeouts;
    private readonly Serilog.ILogger _logger;
    private readonly IStaffDocumentService _staffDocumentService;

    public Handler(IOccamDisputeWithUpdateRequestRepository repository, AssignmentTimeouts assignmentTimeouts, Serilog.ILogger logger, IStaffDocumentService documentService)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _assignmentTimeouts = assignmentTimeouts ?? throw new ArgumentNullException(nameof(assignmentTimeouts));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _staffDocumentService = documentService ?? throw new ArgumentNullException(nameof(documentService));
    }

    public async Task<Response> Handle(Request request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        try
        {
            // todo: add validation on the request
            var parameters = GetParameters(request);

            var pagedCollection = await _repository.GetListAsync(parameters, cancellationToken);

            if (!TimeZoneInfo.TryFindSystemTimeZoneById(request?.Parameters?.TimeZone!, out var timeZoneInfo))
            {
                // the controller action should have validated the time zone
                // this shouldn't happen, but if it does, default to Pacific Time
                timeZoneInfo = TimeZoneInfo.FindSystemTimeZoneById("America/Vancouver");
            }

            // the update request document flags come from COMS, not the database, so they are only set for the
            // current page and cannot be used to filter or sort
            var response = await CreateResponseAsync(pagedCollection, timeZoneInfo, cancellationToken);

            return response;
        }
        catch (Exception exception)
        {
            // generate an error id that we log and return to the client
            string errorId = Guid.NewGuid().ToString("n");

            _logger
                .ForContext("ErrorId", errorId)
                .Error(exception, "Error fetching data from ORDS");

            return new Response(errorId);
        }
    }

    private async Task<Response> CreateResponseAsync(OrdsDataService.OrdsDataServicePagedCollectionResponse<OccamDisputeWithUpdateRequest> pagedCollection, TimeZoneInfo timeZone, CancellationToken cancellationToken)
    {
        if (pagedCollection.Rows is not null)
        {
            var items = pagedCollection.Rows.Select(row => Map(row, timeZone)).ToList();
            await SetUpdateRequestDocumentFlagsAsync(pagedCollection.Rows, items, cancellationToken);

            var offset = pagedCollection.Offset;
            var pageSize = pagedCollection.Fetch;
            var totalRows = pagedCollection.TotalRows;

            int pageNumber = (offset / pageSize) + 1;
            int totalPages = (int)Math.Ceiling((double)totalRows / pageSize);

            var pagedList = new PagedOccamDisputeWithUpdateRequestListItemCollection(items, pageNumber, pageSize, pagedCollection.TotalRows);

            return new Response(pagedList);
        }

        // generate an error id that we log and return to the client
        string errorId = Guid.NewGuid().ToString("n");

        var error = pagedCollection.Errors?.FirstOrDefault();
        var logger = _logger.ForContext("ErrorId", errorId);

        if (error is not null)
        {
            logger
                .ForContext("ErrorCode", error.ErrorCode)
                .ForContext("ErrorMessage", error.ErrorMessage)
                .ForContext("ErrorStack", error.ErrorStack)
                .Error("Error fetching data from ORDS");
        }
        else
        {
            logger
                .Warning("No data returned from ORDS, no error details are available");
        }

        return new Response(errorId);
    }

    private Dictionary<string, string> GetParameters(Request request)
    {
        Dictionary<string, string> parameters = new Dictionary<string, string>();

        AdjustRequest(request);

        AddInclude(parameters, request);
        AddWhere(parameters, request);
        AddOrderBy(parameters, request);
        AddPaging(parameters, request);

        return parameters;
    }

    private void AdjustRequest(Request request)
    {
    }

    private void AddInclude(Dictionary<string, string> parameters, Request request)
    {
    }

    private void AddWhere(Dictionary<string, string> parameters, Request request)
    {
        AddUtcDateRangeFilter(parameters, "submitted_dt", request.Parameters.TimeZone, request.Parameters.From, request.Parameters.Thru);
        AddStartFilter(parameters, "ticket_number_txt", request.Parameters.TicketNumber);
        AddStartFilter(parameters, "upper_disputant_surname_nm", request.Parameters.Surname?.ToUpper(), false);

        // We're hardcoding this to always filter on PEND because that's what V1 API did.
        // Probably this should come from the UI instead?
        // At the very least, it should come from an ENUM, but we don't have an enum for Request Statuses in C# yet
        AddEqualityFilter(parameters, "dispute_update_stat_type_cd", "PEND");

        if (request.Parameters.Status is not null)
        {
            var statusCodes = request.Parameters.Status.Select(s => ToDisputeStatusCode(s));
            parameters.Add("dispute_status_type_cd_in", string.Join(',', statusCodes)); 
        }

        if (request.Parameters.CourtHouseIds is not null)
        {
            var courthouseIds = request.Parameters.CourtHouseIds;
            parameters.Add("court_agen_id_in", string.Join(',', courthouseIds));
        }
    }

    private void AddEqualityFilter(Dictionary<string, string> parameters, string field, string? value, bool toUpper = true)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        value = value.Trim(); // remove wrapping spaces

        if (toUpper)
        {
            value = value.ToUpper();
        }

        parameters.Add($"{field}_eq", $"{value}");
    }

    private void AddStartFilter(Dictionary<string, string> parameters, string field, string? value, bool toUpper = true)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        value = value.Trim(); // remove wrapping spaces

        if (toUpper)
        {
            value = value.ToUpper();
        }

        parameters.Add($"{field}_like", $"{value}%");
    }

    private void AddUtcDateRangeFilter(Dictionary<string, string> parameters, string field, string? timeZone, string? from, string? thru)
    {
        if (from is null && thru is null)
        {
            return;
        }

        timeZone = timeZone ?? "America/Vancouver";
        TimeZoneInfo tz = TimeZoneInfo.FindSystemTimeZoneById(timeZone);

        // convert the from/thru to UTC
        if (from is not null)
        {
            DateTime date = DateTime.ParseExact(from, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            date = TimeZoneInfo.ConvertTimeToUtc(date, tz);
            parameters.Add($"{field}_ge", date.ToString("yyyy-MM-ddTHH:mm:ssZ"));
        }

        if (thru is not null)
        {
            // bump the date by one and search for less than the next day
            DateTime date = DateTime.ParseExact(thru, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            date = date.AddDays(1);
            date = TimeZoneInfo.ConvertTimeToUtc(date, tz);
            parameters.Add($"{field}_lt", date.ToString("yyyy-MM-ddTHH:mm:ssZ"));
        }
    }

    private void AddOrderBy(Dictionary<string, string> parameters, Request request)
    {
        if (request.Parameters.SortBy is null)
        {
            return;
        }

        var buffer = new StringBuilder();
        var clientOrder = request.Parameters.SortBy.ToArray();
        var clientDirection = request.Parameters.SortDirection.ToArray();

        void Append(Collections.SortDirection direction, string target)
        {
            if (buffer.Length > 0)
            {
                buffer.Append(',');
            }
            if (direction == Collections.SortDirection.desc)
            {
                buffer.Append("-");
            }
            buffer.Append(target);
        }

        for (int i = 0; i < clientOrder.Length; i++)
        {
            var item = clientOrder[i];
            var direction = clientDirection[i];

            // map the model to the column name
            string? target = item switch
            {
                "disputeId"                             => "dispute_id",
                "submittedTs"                           => "submitted_dt",
                "ticketNumber"                          => "ticket_number_txt",
                "disputantSurname"                      => "upper_disputant_surname_nm",
                "disputantGivenName1"                   => "upper_disputant_given_1_nm",
                "status"                                => "dispute_status_type_cd",
                "requestCourtAppearanceYn"              => "request_court_appearance_yn",
                "disputantDetectedOcrIssues"            => "disputant_detect_ocr_issues_yn",
                "interpreterRequired"                   => "interpreter_required_yn",
                "userAssignedTo"                        => "user_assigned_to",
                "courthouseLocation"                    => "court_agen_nm",
                "hearingDate"                           => "hearing_dt",
                "updateRequest_OldestDate"              => "update_request_submitted_dt",
                _                                       => null
            };

            if (target is not null)
            {
                Append(direction, target);
            }
            else
            {
                _logger.Warning("Unknown sort column {Column}", item);
            }
        }

        parameters.Add("order", buffer.ToString());
    }

    private void AddPaging(Dictionary<string, string> parameters, Request request)
    {
        if (request.Parameters.PageSize is not null)
        {
            parameters.Add("fetch_rows", request.Parameters.PageSize.Value.ToString());

            if (request.Parameters.PageSize.Value == -1)
            {
                // caller wants all the rows
                parameters.Add("offset_rows", "0");
                return;
            }
        }

        int pageSize = request.Parameters.PageSize ?? 25;

        if (request.Parameters.PageNumber is not null)
        {

            // compute the offset_rows
            int offset = (request.Parameters.PageNumber.Value - 1) * pageSize;
            parameters.Add("offset_rows", offset.ToString());
        }
    }

    private static YesNo? ToYesNo(string? value)
    {
        return value switch
        {
            "Y" => YesNo.Yes,
            "N" => YesNo.No,
            null => null,
            _ => YesNo.Unknown
        };
    }

    private static DisputeListItemStatus ToDisputeStatusEnum(string value)
    {
        return value switch
        {
            "NEW"  => DisputeListItemStatus.NEW,
            "VALD" => DisputeListItemStatus.VALIDATED,
            "PROC" => DisputeListItemStatus.PROCESSING,
            "REJ"  => DisputeListItemStatus.REJECTED,
            "CANC" => DisputeListItemStatus.CANCELLED,
            "CNLD" => DisputeListItemStatus.CONCLUDED,
            _      => DisputeListItemStatus.UNKNOWN,
        };
    }

    private static string? ToDisputeStatusCode(DisputeStatus value)
    {
        return value switch
        {
            DisputeStatus.NEW           => "NEW",
            DisputeStatus.VALIDATED     => "VALD",
            DisputeStatus.PROCESSING    => "PROC",
            DisputeStatus.REJECTED      => "REJ",
            DisputeStatus.CANCELLED     => "CANC",
            DisputeStatus.CONCLUDED     => "CNLD",
            DisputeStatus.UNKNOWN       => null,
            _                           => null,
        };
    }

    /// <summary>
    /// The number of disputes on a page whose documents are looked up in COMS at the same time.
    /// </summary>
    private const int MaxConcurrentDocumentSearches = 4;

    /// <summary>
    /// Sets the document flags on each item from the files in COMS: the documents are not in the database.
    /// </summary>
    private async Task SetUpdateRequestDocumentFlagsAsync(IList<OccamDisputeWithUpdateRequest> rows, IList<OccamDisputeWithUpdateRequestListItemModel> items, CancellationToken cancellationToken)
    {
        var options = new ParallelOptions { MaxDegreeOfParallelism = MaxConcurrentDocumentSearches, CancellationToken = cancellationToken };

        await Parallel.ForEachAsync(Enumerable.Range(0, rows.Count), options, async (index, token) =>
        {
            var dispute = rows[index];
            var item = items[index];

            if (!Guid.TryParse(dispute.notice_of_dispute_guid, out Guid noticeOfDisputeId))
            {
                _logger.Warning("Dispute {DisputeId} has no notice of dispute guid, its update request documents cannot be found", dispute.dispute_id);
                return;
            }

            var search = new DocumentProperties
            {
                NoticeOfDisputeId = noticeOfDisputeId,
                DocumentSource = DocumentSource.Citizen,
                StaffReviewStatus = DisputeUpdateRequestStatus.PENDING.ToString(),
            };

            var files = await _staffDocumentService.FindFilesAsync(search, token);
            var (hasAdjournment, hasWrittenReasons) = GetPendingUpdateRequestDocuments(files);

            item.updateRequest_HasAdjournmentDocument = hasAdjournment ? "Y" : "N";
            item.updateRequest_HasVTWRDocument = hasWrittenReasons ? "Y" : "N";
        });
    }

    /// <summary>
    /// Finds which document types are on a pending update request: files the disputant uploaded that staff have not yet accepted.
    /// Rejected update requests delete their files, and accepted ones mark them ACCEPTED.
    /// </summary>
    internal static (bool HasAdjournment, bool HasWrittenReasons) GetPendingUpdateRequestDocuments(IEnumerable<FileMetadata> files)
    {
        string adjournment = UploadedDocumentType.Adjournment.GetDescription();
        string writtenReasons = UploadedDocumentType.WrittenReasons.GetDescription();
        string pending = DisputeUpdateRequestStatus.PENDING.ToString();

        var pendingFiles = files.Where(f => f.DocumentSource == DocumentSource.Citizen && f.StaffReviewStatus == pending).ToList();

        return (pendingFiles.Any(f => f.DocumentType == adjournment), pendingFiles.Any(f => f.DocumentType == writtenReasons));
    }

    private OccamDisputeWithUpdateRequestListItemModel Map(OccamDisputeWithUpdateRequest dispute, TimeZoneInfo timeZone)
    {
        // all of the == "Y" stuff is a temporary hack to maintain V1 support in the front-end - should probably all be YesNo properties instead of unique enums
        var listItem = new OccamDisputeWithUpdateRequestListItemModel
        {
            disputeId = dispute.dispute_id,
            ticketNumber = dispute.ticket_number_txt,
            submittedTs = dispute.submitted_dt,
            disputantSurname = dispute.disputant_surname_nm,
            disputantGivenName1 = dispute.disputant_given_1_nm,
            disputantGivenName2 = dispute.disputant_given_2_nm,
            disputantGivenName3 = dispute.disputant_given_3_nm,
            status = ToDisputeStatusEnum(dispute.dispute_status_type_cd),
            emailAddress = dispute.email_address_txt,
            emailAddressVerified = dispute.email_verified_yn == "Y", 
            filingDate = dispute.filing_dt,
            requestCourtAppearanceYn = dispute.request_court_appearance_yn == "Y" ? DisputeRequestCourtAppearanceYn.Y : DisputeRequestCourtAppearanceYn.N,
            userAssignedTo = dispute.user_assigned_to,
            userAssignmentReleaseTs = AssignmentTimeouts.GetReleaseTs(dispute.user_assigned_dtm, _assignmentTimeouts.DisputeMinutes, timeZone),
            disputantDetectedOcrIssues = dispute.disputant_detect_ocr_issues_yn == "Y" ? DisputeDisputantDetectedOcrIssues.Y : DisputeDisputantDetectedOcrIssues.N,
            systemDetectedOcrIssues = dispute.system_detect_ocr_issues_yn == "Y" ? DisputeSystemDetectedOcrIssues.Y : DisputeSystemDetectedOcrIssues.N,
            interpreterRequired = dispute.interpreter_required_yn == "Y" ? DisputeInterpreterRequired.Y : DisputeInterpreterRequired.N,
            violationDate = dispute.violation_dt,
            jjAssignedTo = dispute.jj_assigned_to,
            decisionMadeBy = dispute.most_recent_decision_made_by,
            jjDecisionDate = dispute.jj_decision_dt,
            courtAgenId = dispute.court_agen_id?.ToString() ?? string.Empty,
            courtAgenName = dispute.court_agen_nm,
            hearingDate = dispute.hearing_dt,
            updateRequest_OldestDate = dispute.update_request_submitted_dt,
            updateRequest_HasVTWRDocument = "N",
            updateRequest_HasAdjournmentDocument = "N",
        };

        listItem.UtcToLocalTime(timeZone);

        return listItem;
    }
}
