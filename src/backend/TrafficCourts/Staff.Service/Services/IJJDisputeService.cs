using System.Security.Claims;
using TrafficCourts.Domain.Models;
using TrafficCourts.Exceptions;

namespace TrafficCourts.Staff.Service.Services;

public interface IJJDisputeService
{
    /// <summary>Returns all the existing JJ disputes from the database.</summary>
    /// <param name="cancellationToken">A cancellation token that can be used by other objects or threads to receive notice of cancellation.</param>
    /// <param name="jjAssignedTo">If specified, will retrieve the records which are assigned to the specified jj staff</param>
    /// <param name="timeZone"></param>
    /// <returns>A collection of JJDispute objects</returns>
    /// <exception cref="ApiException">A server side error occurred.</exception>
    Task<ICollection<JJDispute>> GetAllJJDisputesAsync(string? jjAssignedTo, TimeZoneInfo timeZone, CancellationToken cancellationToken);

    /// <summary>Returns a specific JJ dispute from the database.</summary>
    /// <param name="ticketNumber">Ticket number of a JJ Dispute record.</param>
    /// <param name="assignVTC">Boolean to indicate need to assign VTC staff.</param>
    /// <param name="timeZone"></param>
    /// <param name="cancellationToken">A cancellation token that can be used by other objects or threads to receive notice of cancellation.</param>
    /// <returns>OK</returns>
    /// <exception cref="ApiException">A server side error occurred.</exception>
    /// <exception cref="ArgumentNullException">Thrown if id is null</exception>
    Task<JJDispute> GetJJDisputeAsync(string ticketNumber, bool assignVTC, TimeZoneInfo timeZone, CancellationToken cancellationToken);

    /// <summary>Returns a specific JJ dispute from the database.</summary>
    /// <param name="ticketNumber">Ticket number of a JJ Dispute record.</param>
    /// <param name="documentType">Which type of document to return.</param>
    /// <param name="cancellationToken">A cancellation token that can be used by other objects or threads to receive notice of cancellation.</param>
    /// <returns>OK</returns>
    /// <exception cref="ApiException">A server side error occurred.</exception>
    /// <exception cref="ArgumentNullException">Thrown if id is null</exception>
    Task<TicketImageDataJustinDocument> GetJustinDocumentAsync(string ticketNumber, DocumentType documentType, CancellationToken cancellationToken);

    /// <summary>Updates the properties of a particular JJ Dispute record based on the given values as well as certain Dispute related data.</summary>
    /// <param name="jjDispute">A modified version of the JJ Dispute record to save.</param>    
    /// <param name="user">The user executing the operation</param>
    /// <param name="timeZone"></param>    
    /// <param name="cancellationToken">A cancellation token that can be used by other objects or threads to receive notice of cancellation.</param>
    /// <returns>The submitted/updated JJ Dispute record.</returns>
    /// <exception cref="ApiException">A server side error occurred.</exception>
    /// <exception cref="ArgumentNullException">Thrown if ticketNumber is null</exception>
    Task<JJDispute> UpdateJJDisputeCascadeAsync(JJDispute jjDispute, ClaimsPrincipal user, TimeZoneInfo timeZone, CancellationToken cancellationToken);

    /// <summary>Updates the properties of a particular JJ Dispute record based on the given values.</summary>
    /// <param name="jjDisputeId">Unique identifier of a JJ Dispute record to modify.</param>
    /// <param name="checkVTC">Boolean to indicate need to check VTC assigned</param>
    /// <param name="jjDispute">A modified version of the JJ Dispute record to save.</param>    
    /// <param name="user">The user executing the operation</param>
    /// <param name="timeZone"></param>    
    /// <param name="cancellationToken">A cancellation token that can be used by other objects or threads to receive notice of cancellation.</param>
    /// <returns>The submitted/updated JJ Dispute record.</returns>
    /// <exception cref="ApiException">A server side error occurred.</exception>
    /// <exception cref="ArgumentNullException">Thrown if ticketNumber is null</exception>
    Task<JJDispute> SubmitAdminResolutionAsync(long jjDisputeId, bool checkVTC, JJDispute jjDispute, ClaimsPrincipal user, TimeZoneInfo timeZone, CancellationToken cancellationToken);

    /// <summary>Updates each JJ Dispute based on the passed in IDs (ticket number) to assign them to a specific JJ or unassign them if JJ not specified.</summary>
    /// <param name="ticketNumbers">List of ticket numbers for JJ Dispute records to be assigend/unassigned.</param>
    /// <param name="username">IDIR username of the JJ that JJ Dispute(s) will be assigned to, if specified. Otherwise JJ Disputes will be unassigned.</param>    
    /// <param name="user">The user executing the operation</param>    
    /// <param name="cancellationToken">A cancellation token that can be used by other objects or threads to receive notice of cancellation.</param>
    /// <returns></returns>
    /// <exception cref="ApiException">A server side error occurred.</exception>
    /// <exception cref="ArgumentNullException">Thrown if ticketNumbers is null</exception>
    Task AssignJJDisputesToJJ(List<string> ticketNumbers, string? username, ClaimsPrincipal user, CancellationToken cancellationToken);

    /// <summary>Updates the status of a particular JJDispute record to REVIEW as well as adds an optional remark that explaining why the status was set to REVIEW.</summary>
    /// <param name="ticketNumber">Ticket number JJ Dispute record.</param>
    /// <param name="remark">The remark or note (max 4000 characters) the JJDispute was set to REVIEW.</param>
    /// <param name="checkVTC">boolean to indicate need to check VTC assigned.</param>
    /// <param name="user">The user executing the operation</param>
    /// <param name="recalled">Indicates the dispute is re-opened by a JJ</param>
    /// <param name="timeZone"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    /// <exception cref="ApiException">A server side error occurred.</exception>
    /// <exception cref="ArgumentNullException">Thrown if ticketNumber is null</exception>
    Task<JJDispute> ReviewJJDisputeAsync(string ticketNumber, string remark, bool checkVTC, ClaimsPrincipal user, bool recalled, TimeZoneInfo timeZone, CancellationToken cancellationToken);

    /// <summary>Updates the status of a particular JJDispute record to REQUIRE_COURT_HEARING as well as adds an optional remark that explaining why the status was set to REVIEW and sets hearing type to COURT_APPEARANCE.</summary>
    /// <param name="ticketNumber">Ticket number for a specific JJ Dispute record.</param>
    /// <param name="remark">The remark or note (max 4000 characters) the JJDispute was set.</param>
    /// <param name="user">The user executing the operation</param>
    /// <param name="timeZone"></param>    
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    /// <exception cref="ApiException">A server side error occurred.</exception>
    /// <exception cref="ArgumentNullException">Thrown if ticketNumber is null</exception>
    Task<JJDispute> RequireCourtHearingJJDisputeAsync(string ticketNumber, string? remark, ClaimsPrincipal user, TimeZoneInfo timeZone, CancellationToken cancellationToken);

    /// <summary>Updates the status of a particular JJDispute record to ACCEPTED.</summary>
    /// <param name="ticketNumber">Ticket number for a specific JJ Dispute record.</param>
    /// <param name="checkVTC">boolean to indicate need to check VTC assigned.</param>
    /// <param name="user">The user executing the operation</param>
    /// <param name="courtAppearanceId">TCVP-3607 The court appearance shown to the user. Required when the dispute has court appearances.</param>
    /// <param name="courtAppearanceModifiedTs">TCVP-3607 The modifiedTs of that court appearance, as it was loaded.</param>
    /// <param name="timeZone"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    /// <exception cref="ApiException">A server side error occurred.</exception>
    /// <exception cref="ArgumentNullException">Thrown if ticketNumber is null</exception>
    Task<JJDispute> AcceptJJDisputeAsync(string ticketNumber, bool checkVTC, ClaimsPrincipal user, long? courtAppearanceId, DateTime? courtAppearanceModifiedTs, TimeZoneInfo timeZone, CancellationToken cancellationToken);

    /// <summary>Updates the status of a particular JJDispute record to CONCLUDED.</summary>
    /// <param name="ticketNumber">Ticket number for a specific JJ Dispute record.</param>
    /// <param name="checkVTC">boolean to indicate need to check VTC assigned.</param>
    /// <param name="user">The user executing the operation</param>
    /// <param name="timeZone"></param>    
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    /// <exception cref="ApiException">A server side error occurred.</exception>
    /// <exception cref="ArgumentNullException">Thrown if ticketNumber is null</exception>
    Task<JJDispute> ConcludeJJDisputeAsync(string ticketNumber, bool checkVTC, ClaimsPrincipal user, TimeZoneInfo timeZone, CancellationToken cancellationToken);

    /// <summary>Updates the status of a particular JJDispute record to CANCELLED.</summary>
    /// <param name="ticketNumber">Ticket number for a specific JJ Dispute record.</param>
    /// <param name="checkVTC">boolean to indicate need to check VTC assigned.</param>
    /// <param name="user">The user executing the operation</param>
    /// <param name="timeZone"></param>    
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    /// <exception cref="ApiException">A server side error occurred.</exception>
    /// <exception cref="ArgumentNullException">Thrown if ticketNumber is null</exception>
    Task<JJDispute> CancelJJDisputeAsync(string ticketNumber, bool checkVTC, ClaimsPrincipal user, TimeZoneInfo timeZone, CancellationToken cancellationToken);

    /// <summary>Updates the status of a particular JJDispute record to CONFIRMED.</summary>
    /// <param name="ticketNumber">Ticket number for a specific JJ Dispute record.</param>
    /// <param name="user">The user executing the operation</param>
    /// <param name="timeZone"></param>    
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    /// <exception cref="ApiException">A server side error occurred.</exception>
    /// <exception cref="ArgumentNullException">Thrown if ticketNumber is null</exception>
    Task<JJDispute> ConfirmJJDisputeAsync(string ticketNumber, ClaimsPrincipal user, TimeZoneInfo timeZone, CancellationToken cancellationToken);

    /// <summary>
    /// Retrieves the display name for the user with the given IDIR from Keycloak.
    /// </summary>
    /// <param name="assignedTo">The user's IDIR</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests</param>
    /// <returns>The user's display name</returns>
    Task<string?> GetDisputeAssignToDisplayNameAsync(string assignedTo, CancellationToken cancellationToken);
}
