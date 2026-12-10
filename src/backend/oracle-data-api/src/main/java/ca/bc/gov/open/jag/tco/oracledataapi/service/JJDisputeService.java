package ca.bc.gov.open.jag.tco.oracledataapi.service;

import java.security.Principal;
import java.util.Comparator;
import java.util.Date;
import java.util.List;
import java.util.NoSuchElementException;
import java.util.Objects;
import java.util.Optional;
import java.util.stream.Collectors;

import javax.transaction.Transactional;
import javax.validation.ConstraintViolationException;

import org.apache.commons.collections4.CollectionUtils;
import org.apache.commons.lang3.ObjectUtils;
import org.apache.commons.lang3.StringUtils;
import org.apache.commons.lang3.time.DateUtils;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.beans.BeanUtils;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.stereotype.Service;

import ca.bc.gov.open.jag.tco.oracledataapi.error.NotAllowedException;
import ca.bc.gov.open.jag.tco.oracledataapi.error.StaleDataException;
import ca.bc.gov.open.jag.tco.oracledataapi.model.ContactType;
import ca.bc.gov.open.jag.tco.oracledataapi.model.CustomUserDetails;
import ca.bc.gov.open.jag.tco.oracledataapi.model.Dispute;
import ca.bc.gov.open.jag.tco.oracledataapi.model.DisputeCount;
import ca.bc.gov.open.jag.tco.oracledataapi.model.JJDispute;
import ca.bc.gov.open.jag.tco.oracledataapi.model.JJDisputeCourtAppearanceAPP;
import ca.bc.gov.open.jag.tco.oracledataapi.model.JJDisputeCourtAppearanceDATT;
import ca.bc.gov.open.jag.tco.oracledataapi.model.JJDisputeCourtAppearanceRoP;
import ca.bc.gov.open.jag.tco.oracledataapi.model.JJDisputeHearingType;
import ca.bc.gov.open.jag.tco.oracledataapi.model.JJDisputeRemark;
import ca.bc.gov.open.jag.tco.oracledataapi.model.JJDisputeStatus;
import ca.bc.gov.open.jag.tco.oracledataapi.model.JJDisputedCount;
import ca.bc.gov.open.jag.tco.oracledataapi.model.Plea;
import ca.bc.gov.open.jag.tco.oracledataapi.model.TicketImageDataDocumentType;
import ca.bc.gov.open.jag.tco.oracledataapi.model.TicketImageDataJustinDocument;
import ca.bc.gov.open.jag.tco.oracledataapi.model.YesNo;
import ca.bc.gov.open.jag.tco.oracledataapi.repository.DisputeRepository;
import ca.bc.gov.open.jag.tco.oracledataapi.repository.JJDisputeRemarkRepository;
import ca.bc.gov.open.jag.tco.oracledataapi.repository.JJDisputeRepository;
import ca.bc.gov.open.jag.tco.oracledataapi.repository.TicketImageDataRepository;
import ca.bc.gov.open.jag.tco.oracledataapi.security.PreAuthenticatedToken;
import net.logstash.logback.argument.StructuredArguments;

@Service
public class JJDisputeService {

	private Logger logger = LoggerFactory.getLogger(DisputeService.class);

	@Autowired
	private JJDisputeRepository jjDisputeRepository;

	@Autowired
	private DisputeRepository disputeRepository;

	@Autowired
	private TicketImageDataRepository ticketImageDataRepository;

	@Autowired
	private JJDisputeRemarkRepository jjDisputeRemarkRepository;

	@Value("${cronjob.jj-dispute.unassign.timeout-minutes:30}")
	private int unassignTimeoutMinutes;

	/**
	 * Retrieves a {@link JJDispute} record by ticketNumber, delegating to CrudRepository
	 * @param ticketNumber the id (primary key) of the JJDispute to retrieve
	 * @return
	 */
	public JJDispute getJJDisputeByTicketNumber(String ticketNumber) {
		return findByTicketNumberUnique(ticketNumber).orElseThrow();
	}

	/**
	 * Retrieves all {@link JJDispute} records, delegating to CrudRepository
	 * @param jjAssignedTo if specified, will filter the result set to those assigned to the specified jj staff.
	 * @param ticketNumber if specified, will filter results by JJDispute.ticketNumber
	 * @return
	 */
	public List<JJDispute> getJJDisputes(String jjAssignedTo, String ticketNumber) {
		if (!StringUtils.isBlank(jjAssignedTo)) {
			return jjDisputeRepository.findByJjAssignedToIgnoreCase(jjAssignedTo);
		} else if (!StringUtils.isBlank(ticketNumber)) {
			return jjDisputeRepository.findByTicketNumber(ticketNumber);
		} else {
			return (List<JJDispute>) jjDisputeRepository.findAll();
		}
	}

	/**
	 * Assigns a specific {@link JJDispute} to the IDIR username of the Staff with a timestamp
	 *
	 * @param ticketNumber
	 * @param principal the current user of the system
	 */
	public boolean assignJJDisputeToVtc(String ticketNumber, Principal principal) {
		if (principal == null || principal.getName() == null || principal.getName().isEmpty()) {
			logger.error("Attempting to set JJDispute to null username - bad method call.");
			throw new NotAllowedException("Cannot set vtc assigned user to null");
		}

		JJDispute jjDispute = findByTicketNumberUnique(ticketNumber).orElseThrow();

		if (StringUtils.isBlank(jjDispute.getVtcAssignedTo()) || jjDispute.getVtcAssignedTo().equals(principal.getName())) {
			jjDisputeRepository.assignJJDisputeVtc(ticketNumber, principal.getName());

			logger.debug("JJDispute with ticket Number {} has been assigned to {}", StructuredArguments.value("ticketNumber", ticketNumber), StructuredArguments.value("userName", principal.getName()));

			return true;
		}

		return false;
	}

	/**
	 * Unassigns all JJDisputes whose assignedTs is older than cronjob.jj-dispute.unassign.timeout-minutes ago, resetting the assignedTo and assignedTs fields.
	 */
	public void unassignJJDisputes() {
		Date olderThan = DateUtils.addMinutes(new Date(), -unassignTimeoutMinutes);
		logger.debug("Unassigning all jj-disputes older than {}", StructuredArguments.value("date", olderThan.toInstant()));
		jjDisputeRepository.unassignJJDisputeVtc(null, olderThan);
	}

	/**
	 * Updates the properties of a specific {@link JJDispute}
	 *
	 * @param ticketNumber
	 * @param {@link JJDispute}
	 * @return
	 */
	@Transactional
	public JJDispute updateJJDispute(String ticketNumber, JJDispute jjDispute, Principal principal) {
		JJDispute jjDisputeToUpdate = findByTicketNumberUnique(ticketNumber).orElseThrow();

		// Update the status of the JJ Dispute if the status is not the same as current one
		if (jjDispute.getStatus() != null &&  jjDisputeToUpdate.getStatus() != jjDispute.getStatus()) {
			jjDisputeToUpdate = setStatus(ticketNumber, jjDispute.getStatus(), principal, null, null, false);
		}

		BeanUtils.copyProperties(jjDispute, jjDisputeToUpdate, "id", "createdBy", "createdTs", "ticketNumber", "jjDisputedCounts", "remarks", "status", "jjDisputeCourtAppearanceRoPs");
		
		// Update the LatestPleaUpdateTs if the LatestPlea is not the same as current one (before we drop and replace the list)
		for (JJDisputedCount jjDisputedCountToUpdate : jjDisputeToUpdate.getJjDisputedCounts()) {
			JJDisputedCount jjDisputedCount = getJjDisputedCount(jjDispute, jjDisputedCountToUpdate.getCount());
			if (jjDisputedCount != null) {				
				Plea uiLatestPlea = jjDisputedCount.getLatestPlea();
				Plea dbLatestPlea = jjDisputedCountToUpdate.getLatestPlea();
				// If the new LatestPlea is null or does not match the current database value, set the LatestPleaUpdateTs to now
				if ((dbLatestPlea == null && uiLatestPlea != null)
						|| (dbLatestPlea != null && !dbLatestPlea.equals(uiLatestPlea))) {
					jjDisputedCount.setLatestPleaUpdateTs(new Date());
				}
			}
		}
		
		// Remove all existing jj disputed counts that are associated to this jj dispute
		if (jjDisputeToUpdate.getJjDisputedCounts() != null) {
			jjDisputeToUpdate.getJjDisputedCounts().clear();
		}
		// Add updated ticket counts
		jjDisputeToUpdate.addJJDisputedCounts(jjDispute.getJjDisputedCounts());
		
		// TCVP-3074: Set all UNKNOWN includesSurcharge to null since database field does not allow more than 1 character
		jjDisputeToUpdate.getJjDisputedCounts().stream()
	    	.filter(jjDisputedCount -> YesNo.UNKNOWN.equals(jjDisputedCount.getIncludesSurcharge()))
	    	.forEach(jjDisputedCount -> jjDisputedCount.setIncludesSurcharge(null));

		// TCVP-3424: Set all UNKNOWN grantTimeToPay to null since database field does not allow more than 1 character
		jjDisputeToUpdate.getJjDisputedCounts().stream()
	     	.filter(jjDisputedCount -> YesNo.UNKNOWN.equals(jjDisputedCount.getGrantTimeToPay()))
	     	.forEach(jjDisputedCount -> jjDisputedCount.setGrantTimeToPay(null));

		// Remove all existing jj dispute court appearances that are associated to this jj dispute
		if (jjDisputeToUpdate.getJjDisputeCourtAppearanceRoPs() != null) {
			jjDisputeToUpdate.getJjDisputeCourtAppearanceRoPs().clear();
		}
		// Add updated court appearances
		if (jjDispute.getJjDisputeCourtAppearanceRoPs() != null && jjDispute.getJjDisputeCourtAppearanceRoPs().size() > 0) {
			jjDisputeToUpdate.addJJDisputeCourtAppearances(
						jjDispute.getJjDisputeCourtAppearanceRoPs().stream()
							.filter(p -> p.getId() != null)
							.collect(Collectors.toList())
					);
		}


		if (jjDispute.getRemarks() != null && jjDispute.getRemarks().size() > 0) {

			if (principal == null || principal.getName() == null || principal.getName().isBlank()) {
				logger.error("Attempting to save a remark with no user data - bad method call.");
				throw new NotAllowedException("Cannot set a remark from unknown user");
			}

			// Add the authenticated user's full name to the remark for new remarks
			for (JJDisputeRemark remark : jjDispute.getRemarks()) {
				if(remark.getId() == null || remark.getId() == 0) {
					remark.setUserFullName(principal.getName());
					jjDisputeRemarkRepository.saveAndFlush(remark);
				}
			}
		}

		return jjDisputeRepository.saveAndFlush(jjDisputeToUpdate);
	}

	/**
	 * Retrieves the JJDisputedCount object from a JJDispute object based on the given count index.
	 *
	 * @param jjDispute The JJDispute object to search within.
	 * @param countNo   The count number to match.
	 * @return The JJDisputedCount object that matches the given count number, or null if not found.
	 */
	private JJDisputedCount getJjDisputedCount(JJDispute jjDispute, Integer countNo) {
		if (countNo == null) {
			return null;
		}
		for (JJDisputedCount jjDisputedCount : jjDispute.getJjDisputedCounts()) {
			if (countNo.equals(jjDisputedCount.getCount())) {
				return jjDisputedCount;
			}
		}
		return null;
	}

	/**
	 * Updates the properties of a specific {@link JJDispute} as well as related {@link Dispute} data
	 *
	 * @param ticketNumber
	 * @param {@link JJDispute}
	 * @return
	 */
	@Transactional
	public JJDispute updateJJDisputeCascade(String ticketNumber, JJDispute jjDispute, Principal principal) {

		// TCVP-1981 Update certain fields on the related OCCAM Dispute as well.
		Dispute dispute = disputeRepository.findById(jjDispute.getOccamDisputeId()).orElseThrow();
		dispute.setDisputantGivenName1(jjDispute.getOccamDisputantGiven1Nm());
		dispute.setDisputantGivenName2(jjDispute.getOccamDisputantGiven2Nm());
		dispute.setDisputantGivenName3(jjDispute.getOccamDisputantGiven3Nm());
		dispute.setDisputantSurname(jjDispute.getOccamDisputantSurnameNm());
		if (!ContactType.INDIVIDUAL.equals(dispute.getContactTypeCd())) {
			dispute.setContactGiven1Nm(jjDispute.getContactGivenName1());
			dispute.setContactGiven2Nm(jjDispute.getContactGivenName2());
			dispute.setContactGiven3Nm(jjDispute.getContactGivenName3());
			dispute.setContactSurnameNm(jjDispute.getContactSurname());
		}
		dispute.setLawyerGivenName1(jjDispute.getLawyerGivenName1());
		dispute.setLawyerGivenName2(jjDispute.getLawyerGivenName2());
		dispute.setLawyerGivenName3(jjDispute.getLawyerGivenName3());
		dispute.setLawyerSurname(jjDispute.getLawyerSurname());
		dispute.setLawFirmName(jjDispute.getLawFirmName());
		dispute.setWitnessNo(jjDispute.getWitnessNo());
		dispute.setInterpreterLanguageCd(jjDispute.getInterpreterLanguageCd());
		for (JJDisputedCount jjDisputedCount : jjDispute.getJjDisputedCounts()) {
			for (DisputeCount disputeCount : dispute.getDisputeCounts()) {
				if (disputeCount.getCountNo() == jjDisputedCount.getCount().intValue()) {
					disputeCount.setRequestCourtAppearance(jjDisputedCount.getAppearInCourt());
					disputeCount.setRequestTimeToPay(jjDisputedCount.getRequestTimeToPay());
					disputeCount.setRequestReduction(jjDisputedCount.getRequestReduction());
					break;
				}
			}
		}

		disputeRepository.update(dispute);

		return updateJJDispute(ticketNumber, jjDispute, principal);
	}

	/**
	 * Assigns a one or more {@link JJDispute} to the IDIR username of the JJ, or unassigns them if username not specified
	 *
	 * @param List of ticketNumber
	 * @param IDIR username of the JJ
	 */
	public void assignJJDisputesToJJ(List<String> ticketNumbers, String username) {
		if (ticketNumbers == null || ticketNumbers.isEmpty()) {
			logger.error("No JJDispute ticket numbers passed to assign to a username - bad method call.");
			throw new ConstraintViolationException("Cannot set empty list of ticket numbers to username - bad method call.", null);
		}

		for (String ticketNumber : ticketNumbers) {
			// Find the jj-dispute to be assigned to the username
			JJDispute jjDispute = findByTicketNumberUnique(ticketNumber).orElseThrow();

			if (jjDispute == null) {
				logger.error("Could not find JJDispute to be assigned to the JJ for the given ticket number: {} - element not found.", StructuredArguments.value("ticketNumber", ticketNumber));
				throw new NoSuchElementException("Could not find JJDispute to be assigned to the JJ for the given ticket number: " + ticketNumber);
			}

			jjDisputeRepository.assignJJDisputeJj(ticketNumber, username);
			if (!StringUtils.isBlank(username)) {
				logger.debug("JJDispute with ticket number {} has been assigned to JJ {}", StructuredArguments.value("ticketNumber", ticketNumber), StructuredArguments.value("userName", username));
			} else {
				logger.debug("Unassigned JJDispute with ticket number {} ", StructuredArguments.value("ticketNumber", ticketNumber));
			}
		}
	}

	/**
	 * Updates the status of a specific {@link JJDispute}
	 *
	 * @param ticketNumber
	 * @param JJDisputeStatus
	 * @param principal
	 * @param remark note by the staff if the status is REVIEW.
	 * @return the saved JJDispute
	 */
	public JJDispute setStatus(String ticketNumber, JJDisputeStatus jjDisputeStatus, Principal principal, String remark,
			String adjudicatorPartId, boolean recalled) {
		return setStatus(ticketNumber, jjDisputeStatus, principal, remark, adjudicatorPartId, recalled, null, null);
	}

	/**
	 * Sets the status of a specific {@link JJDispute} to ACCEPTED, sending the court appearance the user was looking at
	 * to JUSTIN.
	 *
	 * @param ticketNumber
	 * @param principal
	 * @param adjudicatorPartId the participant ID of the JJ who made the decision
	 * @param courtAppearanceId TCVP-3607 the court appearance shown to the user. Required when the dispute has court appearances.
	 * @param courtAppearanceModifiedTs TCVP-3607 that court appearance's modifiedTs as it was loaded
	 * @return the saved JJDispute
	 */
	public JJDispute accept(String ticketNumber, Principal principal, String adjudicatorPartId, Long courtAppearanceId,
			Date courtAppearanceModifiedTs) {
		return setStatus(ticketNumber, JJDisputeStatus.ACCEPTED, principal, null, adjudicatorPartId, false, courtAppearanceId,
				courtAppearanceModifiedTs);
	}

	private JJDispute setStatus(String ticketNumber, JJDisputeStatus jjDisputeStatus, Principal principal, String remark,
			String adjudicatorPartId, boolean recalled, Long courtAppearanceId, Date courtAppearanceModifiedTs) {
		if (jjDisputeStatus == null) {
			logger.error("Attempting to set JJDispute status to null - bad method call.");
			throw new NotAllowedException("Cannot set JJDispute status to null");
		}

		if (principal == null || principal.getName() == null || principal.getName().isBlank()) {
			logger.error("Attempting to set the status with no user data - bad method call.");
			throw new NotAllowedException("Cannot set the status from unknown user");
		}

		JJDispute jjDisputeToUpdate = findByTicketNumberUnique(ticketNumber).orElseThrow();
		
		JJDispute jjDisputeToReturn = new JJDispute();

		// TCVP-1435 - business rules
		// - current status can be unchanged
		// - current status must be REQUIRE_COURT_HEARING to change to HEARING_SCHEDULED
		// - current status must be NEW, IN_PROGRESS, HEARING_SCHEDULED to change to IN_PROGRESS
		// - current status must be ACCEPTED, CONCLUDED, CONFIRMED, REVIEW to change to REVIEW
		// - current status must be NEW, IN_PROGRESS, REVIEW, CONFIRMED, HEARING_SCHEDULED to change to CONFIRMED
		// - current status must be NEW, REVIEW, IN_PROGRESS, or same to change to REQUIRE_COURT_HEARING, DATA_UPDATE, REQUIRE_MORE_INFO
		// - current status must be CONFIRMED to change to ACCEPTED
		// - current status can be anything to change to CANCELLED or CONCLUDED
		switch (jjDisputeStatus) {
		case HEARING_SCHEDULED:
			if (!List.of(JJDisputeStatus.REQUIRE_COURT_HEARING, JJDisputeStatus.HEARING_SCHEDULED).contains(jjDisputeToUpdate.getStatus())) {
				throw new NotAllowedException("Changing the status of a JJ Dispute record from %s to %s is not permitted.", jjDisputeToUpdate.getStatus(), jjDisputeStatus);
			}
			break;
		case IN_PROGRESS:
			if (!List.of(JJDisputeStatus.NEW, JJDisputeStatus.HEARING_SCHEDULED, JJDisputeStatus.IN_PROGRESS).contains(jjDisputeToUpdate.getStatus())) {
				throw new NotAllowedException("Changing the status of a JJ Dispute record from %s to %s is not permitted.", jjDisputeToUpdate.getStatus(), jjDisputeStatus);
			}
			break;
		case REVIEW:
			if (!List.of(JJDisputeStatus.CONFIRMED, JJDisputeStatus.REVIEW, JJDisputeStatus.ACCEPTED, JJDisputeStatus.CONCLUDED).contains(jjDisputeToUpdate.getStatus())) {
				throw new NotAllowedException("Changing the status of a JJ Dispute record from %s to %s is not permitted.", jjDisputeToUpdate.getStatus(), jjDisputeStatus);
			}
			break;
		case CONFIRMED:
			if (!List.of(JJDisputeStatus.REVIEW, JJDisputeStatus.NEW, JJDisputeStatus.HEARING_SCHEDULED, JJDisputeStatus.IN_PROGRESS, JJDisputeStatus.CONFIRMED).contains(jjDisputeToUpdate.getStatus())) {
				throw new NotAllowedException("Changing the status of a JJ Dispute record from %s to %s is not permitted.", jjDisputeToUpdate.getStatus(), jjDisputeStatus);
			}
			break;
		case NEW:
			if (!List.of(JJDisputeStatus.NEW).contains(jjDisputeToUpdate.getStatus())) {
				throw new NotAllowedException("Changing the status of a JJ Dispute record from %s to %s is not permitted.", jjDisputeToUpdate.getStatus(), jjDisputeStatus);
			}
			break;
		case DATA_UPDATE:
			if (!List.of(JJDisputeStatus.NEW, JJDisputeStatus.IN_PROGRESS, JJDisputeStatus.REVIEW, JJDisputeStatus.DATA_UPDATE, JJDisputeStatus.HEARING_SCHEDULED).contains(jjDisputeToUpdate.getStatus())) {
				throw new NotAllowedException("Changing the status of a JJ Dispute record from %s to %s is not permitted.", jjDisputeToUpdate.getStatus(), jjDisputeStatus);
			}
			break;
		case REQUIRE_COURT_HEARING:
			if (!List.of(JJDisputeStatus.NEW, JJDisputeStatus.IN_PROGRESS, JJDisputeStatus.HEARING_SCHEDULED, JJDisputeStatus.REVIEW, JJDisputeStatus.CONFIRMED, JJDisputeStatus.REQUIRE_COURT_HEARING).contains(jjDisputeToUpdate.getStatus())) {
				throw new NotAllowedException("Changing the status of a JJ Dispute record from %s to %s is not permitted.", jjDisputeToUpdate.getStatus(), jjDisputeStatus);
			}
			break;
		case REQUIRE_MORE_INFO:
			if (!List.of(JJDisputeStatus.NEW, JJDisputeStatus.IN_PROGRESS, JJDisputeStatus.REVIEW, JJDisputeStatus.REQUIRE_MORE_INFO, JJDisputeStatus.HEARING_SCHEDULED).contains(jjDisputeToUpdate.getStatus())) {
				throw new NotAllowedException("Changing the status of a JJ Dispute record from %s to %s is not permitted.", jjDisputeToUpdate.getStatus(), jjDisputeStatus);
			}
			break;
		case ACCEPTED:
			if (!List.of(JJDisputeStatus.CONFIRMED, JJDisputeStatus.ACCEPTED).contains(jjDisputeToUpdate.getStatus())) {
				throw new NotAllowedException("Changing the status of a JJ Dispute record from %s to %s is not permitted.", jjDisputeToUpdate.getStatus(), jjDisputeStatus);
			}
			break;
		case CANCELLED:
			break;
		case CONCLUDED:
			break;
		default:
			// This should never happen, but if so, then it means a new JJDisputeStatus was added and these business rules were not updated accordingly.
			logger.error("A JJ Dispute record has an unknown status {} - bad object state.", StructuredArguments.value("disputeStatus", jjDisputeToUpdate.getStatus().toString()));
			throw new NotAllowedException("Unknown status of a JJ Dispute record: %s", jjDisputeToUpdate.getStatus());
		}

		// Calculate duplicate data for denormalization
		// TCVP-3607 On accept, use the court appearance the user was looking at, rather than selecting one here.
		JJDisputeCourtAppearanceRoP courtAppearance = JJDisputeStatus.ACCEPTED.equals(jjDisputeStatus)
				? findAcceptedCourtAppearance(jjDisputeToUpdate, adjudicatorPartId, courtAppearanceId, courtAppearanceModifiedTs)
				: findCourtAppearanceByJJDispute(jjDisputeToUpdate, adjudicatorPartId, jjDisputeStatus);
		Long selectedCourtAppearanceId = courtAppearance != null && courtAppearance.getId() != null ? courtAppearance.getId() : null;
		YesNo seizedYn = courtAppearance != null ? courtAppearance.getJjSeized() : null;
		JJDisputeCourtAppearanceAPP aattCd = courtAppearance != null ? courtAppearance.getAppCd() : null;
		JJDisputeCourtAppearanceDATT dattCd = courtAppearance != null ? courtAppearance.getDattCd() : null;

		CustomUserDetails user = (CustomUserDetails) ((PreAuthenticatedToken) principal).getPrincipal();
		String staffPartId = user.getPartId(); // staffPartId comes from the person currently logged in, the Principal (aka. CustomUserDetails).

		if (courtAppearance != null && StringUtils.isBlank(staffPartId)) {
			logger.error("Updating a court appearance requires a staff part id. staffPartId is null.");
			throw new NotAllowedException("Updating a court appearance requires a staff part id.");
		}
		
		// TCVP-2615 Allow JJs to re-open a accepted or concluded dispute by setting the status to "review required"
		if (JJDisputeStatus.REVIEW.equals(jjDisputeStatus) && recalled && 
			courtAppearance.getAppearanceTs() != null && !DateUtils.isSameDay(courtAppearance.getAppearanceTs(), new Date())) {
				logger.warn("Make sure there is a court appearance associated to the dispute with ID: {} and has a current hearing date = today's date.", 
						StructuredArguments.value("disputeID", jjDisputeToUpdate.getId().toString()));
				throw new NotAllowedException("Recalling and opening a dispute is only allowed if the DCF's current hearing date = today's date.");
		}
		
		if (JJDisputeStatus.REVIEW.equals(jjDisputeStatus) && !recalled && 
				!List.of(JJDisputeStatus.CONFIRMED, JJDisputeStatus.REVIEW).contains(jjDisputeToUpdate.getStatus())) {
			throw new NotAllowedException("Changing the status of a JJ Dispute record from %s to %s is not permitted.", jjDisputeToUpdate.getStatus(), jjDisputeStatus);
		}	
		
		jjDisputeRepository.setStatus(jjDisputeToUpdate.getId(), jjDisputeStatus, principal.getName(), selectedCourtAppearanceId, seizedYn , adjudicatorPartId, aattCd, dattCd, staffPartId);

		// Set remarks with user's full name if a remark note is provided along with the status update
		if(!StringUtils.isBlank(remark)) {
			addRemark(jjDisputeToUpdate.getId(), remark, principal);
		}
		
		jjDisputeToReturn = findByTicketNumberUnique(ticketNumber).orElseThrow();
		
		if (recalled) {
			jjDisputeToReturn.setRecalled(true);
		}

		return jjDisputeToReturn;
	}

	/**
	 * TCVP-3607 Finds the court appearance to send to JUSTIN on accept: the one the user was looking at.
	 * The caller must say which court appearance that was, and it must be unchanged since it was loaded, otherwise
	 * the accept is rejected so the user can refresh. This used to select the appearance here instead, and picked
	 * the earliest one, so accepting an adjourned file updated the old JUSTIN appearance.
	 *
	 * @param jjDispute the dispute as it is now in the database
	 * @param partId the adjudicator's participant ID. Without it, JUSTIN is not updated (TCVP-1968).
	 * @param courtAppearanceId the court appearance shown to the user
	 * @param courtAppearanceModifiedTs that court appearance's modifiedTs as it was loaded
	 * @return the court appearance, or null if the dispute has none or there is no partId
	 * @throws IllegalArgumentException if the dispute has court appearances but no courtAppearanceId was given
	 * @throws StaleDataException if the court appearance is not on this dispute, or has changed since it was loaded
	 */
	private JJDisputeCourtAppearanceRoP findAcceptedCourtAppearance(JJDispute jjDispute, String partId, Long courtAppearanceId,
			Date courtAppearanceModifiedTs) {
		List<JJDisputeCourtAppearanceRoP> courtAppearances = CollectionUtils.isEmpty(jjDispute.getJjDisputeCourtAppearanceRoPs())
				? List.of()
				: jjDispute.getJjDisputeCourtAppearanceRoPs().stream().filter(p -> p.getId() != null).collect(Collectors.toList());

		if (courtAppearances.isEmpty()) {
			return null;
		}

		if (courtAppearanceId == null) {
			throw new IllegalArgumentException("A court appearance must be given to accept this dispute. Close it, open it again from the list and try again.");
		}

		JJDisputeCourtAppearanceRoP courtAppearance = courtAppearances.stream()
				.filter(p -> courtAppearanceId.equals(p.getId()))
				.findFirst()
				.orElseThrow(() -> {
					logger.warn("Court appearance {} is not on JJ dispute {}.", StructuredArguments.value("courtAppearanceId", courtAppearanceId),
							StructuredArguments.value("disputeID", jjDispute.getId()));
					return new StaleDataException("The court appearance shown is no longer on this dispute. Close it, open it again from the list and try again.");
				});

		// Compare the instants: a java.sql.Timestamp never equals() a java.util.Date
		Long currentTime = courtAppearance.getModifiedTs() == null ? null : courtAppearance.getModifiedTs().getTime();
		Long loadedTime = courtAppearanceModifiedTs == null ? null : courtAppearanceModifiedTs.getTime();
		if (!Objects.equals(currentTime, loadedTime)) {
			logger.warn("Court appearance {} changed after it was loaded.", StructuredArguments.value("courtAppearanceId", courtAppearanceId));
			throw new StaleDataException("The court appearance has changed since this dispute was opened. Close it, open it again from the list and try again.");
		}

		// TCVP-1968: Only update JUSTIN if partId is provided
		return partId == null ? null : courtAppearance;
	}

	/**
	 * Helper method to find a JJDisputeCourtAppearanceRoP for the given JJDispute when it is recalled (set to REVIEW).
	 * Accept uses {@link #findAcceptedCourtAppearance} instead.
	 * @param jjDispute
	 * @param partId
	 * @return
	 */
	private JJDisputeCourtAppearanceRoP findCourtAppearanceByJJDispute(JJDispute jjDispute, String partId, JJDisputeStatus jjDisputeStatus) {
		if (!CollectionUtils.isEmpty(jjDispute.getJjDisputeCourtAppearanceRoPs()) && JJDisputeStatus.REVIEW.equals(jjDisputeStatus)) {
			// TCVP-2615 Allow returning latest record if the status is being set to REVIEW
			// TCVP-3607 Sort newest first so the latest appearance is returned. This previously sorted oldest first.
			// Appearances with no date sort last.
			return jjDispute.getJjDisputeCourtAppearanceRoPs().stream()
					.filter(p -> p.getId() != null)
					.sorted(new Comparator<JJDisputeCourtAppearanceRoP>() {
						@Override
						public int compare(JJDisputeCourtAppearanceRoP o1, JJDisputeCourtAppearanceRoP o2) {
							return ObjectUtils.compare(o2.getAppearanceTs(), o1.getAppearanceTs());
						}
					})
					.findFirst()
					.orElse(null);
		}
		return null;
	}

	/**
	 * Updates the status of a specific {@link JJDispute} to REQUIRE_COURT_HEARING, hearing type to COURT_APPEARANCE
	 *
	 * @param id
	 * @param remark note by the staff
	 * @return the saved JJDispute
	 */
	public JJDispute requireCourtHearing(String id, Principal principal, String remark) {

		JJDispute jjDisputeToUpdate = findByTicketNumberUnique(id).orElseThrow();

		jjDisputeToUpdate = this.setStatus(id, JJDisputeStatus.REQUIRE_COURT_HEARING, principal, remark, null, false);
		jjDisputeToUpdate.setHearingType(JJDisputeHearingType.COURT_APPEARANCE);

		return jjDisputeRepository.saveAndFlush(jjDisputeToUpdate);
	}

	/**
	 * Gets a Ticket Image by ticketNumber. Callers can optionally throw {@link NoSuchElementException} if not found.
	 * @param ticketNumber
	 * @param documentType
	 * @return
	 */
	public TicketImageDataJustinDocument getTicketImageByTicketNumber(String ticketNumber, TicketImageDataDocumentType documentType) {

		List<JJDispute> jjDisputes = jjDisputeRepository.findByTicketNumber(ticketNumber);
		if (jjDisputes.isEmpty()) {
			logger.error("Cant find JJDispute by ticketNumber {}.", StructuredArguments.value("ticketNumber", ticketNumber));
			return null;
		}

		// Get justin document by rcc id and document type. There should be one and only one.
		TicketImageDataJustinDocument ticketImage = ticketImageDataRepository.getTicketImageByRccId(jjDisputes.get(0).getJustinRccId(), documentType.getShortName());
		if (ticketImage == null) {
			logger.error("Cant find Ticket Image by ticketNumber {} and type {}.", StructuredArguments.value("ticketNumber", ticketNumber), StructuredArguments.value("documentType", documentType));
			return null;
		}

		return ticketImage;
	}

	/**
	 * Creates a new remark with the user name and surname who added the remark and adds it to the given {@link JJDispute}
	 *
	 * @param ticketNumber
	 * @param remark
	 * @param principal
	 * @return the saved JJDispute
	 */
	private void addRemark(Long jjDisputeId, String remark, Principal principal) {
		JJDisputeRemark jjDisputeRemark = new JJDisputeRemark();
		jjDisputeRemark.setJjDispute(new JJDispute(jjDisputeId));
		jjDisputeRemark.setNote(remark);
		jjDisputeRemark.setRemarksMadeTs(new Date());
		jjDisputeRemark.setUserFullName(principal.getName());
		jjDisputeRemarkRepository.saveAndFlush(jjDisputeRemark);
	}

	/**
	 * Finds a JJDispute by ticketNumber. Callers can optionally throw {@link NoSuchElementException} if not found.
	 * @param ticketNumber
	 * @return
	 */
	private Optional<JJDispute> findByTicketNumberUnique(String ticketNumber) {
		// Find a JJDispute by ticketNumber. There should be one and only one record - this field "should" be unique.
		List<JJDispute> jjDisputes = jjDisputeRepository.findByTicketNumber(ticketNumber);
		if (jjDisputes.isEmpty()) {
			logger.error("Cant find JJDispute by ticketNumber {}.", StructuredArguments.value("ticketNumber", ticketNumber));
			return Optional.empty();
		}

		if (jjDisputes.size() > 1) {
			logger.error("Found more than one JJDispute for the given ticketNumber {} - should be unique. Using first one found.", StructuredArguments.value("ticketNumber", ticketNumber));
		}

		JJDispute jjDispute = jjDisputes.get(0);
		return Optional.of(jjDispute);
	}

	/**
	 * Deletes a specific {@link Dispute} by using the jjDisputeId or TicketNumber
	 *
	 * @param id of the JJDispute to be deleted
	 * @param ticketNumber of the JJDispute to be deleted
	 */
	public void delete(Long id, String ticketNumber) {
		jjDisputeRepository.deleteByIdOrTicketNumber(id, ticketNumber);
	}
}