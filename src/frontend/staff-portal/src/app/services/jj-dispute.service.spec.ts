import { of, throwError } from 'rxjs';
import { JJDisputeService } from './jj-dispute.service';

describe('JJDisputeService', () => {
  describe('apiJjTicketNumberAcceptPut (TCVP-3607)', () => {
    let jjApiService: jasmine.SpyObj<any>;
    let toastService: jasmine.SpyObj<any>;
    let logger: jasmine.SpyObj<any>;
    let service: JJDisputeService;
    const genericError = 'generic dispute error';

    beforeEach(() => {
      jjApiService = jasmine.createSpyObj('JJService', ['apiJjTicketNumberAcceptPut']);
      jjApiService.apiJjTicketNumberAcceptPut.and.returnValue(of({}));
      toastService = jasmine.createSpyObj('ToastService', ['openErrorToast']);
      logger = jasmine.createSpyObj('LoggerService', ['info', 'error']);
      const store = jasmine.createSpyObj('Store', ['dispatch']);
      const configService = { dispute_error: genericError } as any;
      service = new JJDisputeService(toastService, logger, configService, jjApiService, null as any, null as any, store, null as any, null as any);
    });

    it('shows only the userMessage and logs the detail when the API sends one (court appearance changed, 412)', () => {
      const userMessage = 'This dispute has been updated since you opened it. Go back to the listing page, re-open the dispute, and try your action again.';
      const detail = '{"status":"PRECONDITION_FAILED","message":"Data Changed"}';
      jjApiService.apiJjTicketNumberAcceptPut.and.returnValue(throwError(() => ({ status: 412, error: { userMessage, detail } })));

      service.apiJjTicketNumberAcceptPut('AJ201092461', true, { id: 427, modifiedTs: '2026-11-27T10:15:30' }).subscribe({ error: () => undefined });

      expect(toastService.openErrorToast).toHaveBeenCalledOnceWith(userMessage, 'Close', { duration: 15000 });
      expect(logger.error).toHaveBeenCalledWith(jasmine.any(String), detail);
    });

    it('keeps the generic message when the API sends no userMessage, even for a 412', () => {
      jjApiService.apiJjTicketNumberAcceptPut.and.returnValue(throwError(() => ({ status: 412, error: { errors: ['old format'] } })));

      service.apiJjTicketNumberAcceptPut('AJ201092461', true, undefined).subscribe({ error: () => undefined });

      expect(toastService.openErrorToast).toHaveBeenCalledWith(genericError);
      expect(toastService.openErrorToast).not.toHaveBeenCalledWith('old format', jasmine.anything(), jasmine.anything());
    });

    it('keeps the generic message for other errors', () => {
      jjApiService.apiJjTicketNumberAcceptPut.and.returnValue(throwError(() => ({ status: 500, error: {} })));

      service.apiJjTicketNumberAcceptPut('AJ201092461', true, undefined).subscribe({ error: () => undefined });

      expect(toastService.openErrorToast).toHaveBeenCalledWith(genericError);
    });

    it('sends the id and modifiedTs of the court appearance shown', () => {
      service.apiJjTicketNumberAcceptPut('AJ201092461', true, { id: 427, modifiedTs: '2026-11-27T10:15:30' }).subscribe();

      expect(jjApiService.apiJjTicketNumberAcceptPut).toHaveBeenCalledWith('AJ201092461', true, 427, '2026-11-27T10:15:30');
    });

    it('sends no court appearance when the dispute has none', () => {
      service.apiJjTicketNumberAcceptPut('AJ201092461', false, undefined).subscribe();

      expect(jjApiService.apiJjTicketNumberAcceptPut).toHaveBeenCalledWith('AJ201092461', false, undefined, undefined);
    });
  });
});
