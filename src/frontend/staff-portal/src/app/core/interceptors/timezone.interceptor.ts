import { Injectable } from '@angular/core';
import { HttpEvent, HttpHandler, HttpInterceptor, HttpRequest } from '@angular/common/http';
import { Observable } from 'rxjs';

/**
 * The user's IANA time zone, as sent to the API in the X-Timezone header.
 */
export function userTimeZone(): string {
  return Intl.DateTimeFormat().resolvedOptions().timeZone ?? "America/Vancouver";
}

@Injectable()
export class TimezoneInterceptor implements HttpInterceptor {
  intercept(req: HttpRequest<any>, next: HttpHandler): Observable<HttpEvent<any>> {
    const timeZone = userTimeZone();
    const clonedRequest = req.clone({
      setHeaders: {
        'X-Timezone': timeZone
      }
    });
    return next.handle(clonedRequest);
  }
}
