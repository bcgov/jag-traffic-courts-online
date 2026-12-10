package ca.bc.gov.open.jag.tco.oracledataapi.error;

/**
 * Thrown when a request was based on data that has since changed (for example, a court appearance that was
 * updated or removed after the user loaded the screen). Returned as HTTP 412 so the user can refresh and retry.
 */
public class StaleDataException extends RuntimeException {

	private static final long serialVersionUID = 1L;

	public StaleDataException(String reason, Object... args) {
		super(String.format(reason, args));
	}

}
