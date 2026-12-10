import { Pipe, PipeTransform } from '@angular/core';
import { userTimeZone } from '@core/interceptors/timezone.interceptor';

/**
 * Formats an assignment release timestamp for a tooltip, for example "Locked until about 10:35 a.m. PT".
 * The time is shown in the user's time zone with a generic zone name (PT, MT), because BC is on
 * permanent daylight time and "PDT"/"PST" would be confusing. en-CA avoids the "PT (Canada)" suffix
 * en-US adds now that Canadian and US Pacific time differ in winter. The time is approximate because
 * the unassign job runs on a schedule, so the lock can be held for a few minutes longer.
 */
@Pipe({
  name: 'assignmentRelease',
  standalone: false,
})
export class AssignmentReleasePipe implements PipeTransform {
  transform(value: string | null | undefined, timeZone: string = userTimeZone()): string {
    if (!value) {
      return '';
    }

    const releaseTs = new Date(value);
    if (isNaN(releaseTs.getTime())) {
      return '';
    }

    const time = new Intl.DateTimeFormat('en-CA', {
      hour: 'numeric',
      minute: '2-digit',
      timeZone: timeZone,
      timeZoneName: 'shortGeneric',
    }).format(releaseTs);

    return `Locked until about ${time}`;
  }
}
