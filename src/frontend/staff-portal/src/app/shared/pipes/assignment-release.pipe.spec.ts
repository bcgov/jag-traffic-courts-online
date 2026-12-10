import { AssignmentReleasePipe } from './assignment-release.pipe';

describe('AssignmentReleasePipe', () => {
  it('create an instance', () => {
    const pipe = new AssignmentReleasePipe();
    expect(pipe).toBeTruthy();
  });

  it('should handle null and empty values', () => {
    const pipe = new AssignmentReleasePipe();
    expect(pipe.transform(null)).toBe('');
    expect(pipe.transform(undefined)).toBe('');
    expect(pipe.transform('')).toBe('');
  });

  it('should handle an invalid value', () => {
    const pipe = new AssignmentReleasePipe();
    expect(pipe.transform('not a date')).toBe('');
  });

  it('should show the time in the given time zone with a generic zone name', () => {
    const pipe = new AssignmentReleasePipe();
    const after = pipe.transform('2027-07-10T10:35:00-07:00', 'America/Edmonton');
    expect(after).toMatch(/^Locked until about 11:35\sa\.m\.\sMT$/);
  });

  it('should keep the instant when the offset differs from the display zone', () => {
    const pipe = new AssignmentReleasePipe();
    const after = pipe.transform('2027-07-10T17:35:00Z', 'America/Edmonton');
    expect(after).toMatch(/^Locked until about 11:35\sa\.m\.\sMT$/);
  });

  it('should show PT for BC year-round, without a Canada suffix', () => {
    const pipe = new AssignmentReleasePipe();
    expect(pipe.transform('2026-11-10T10:35:00-07:00', 'America/Vancouver')).toMatch(/^Locked until about 10:35\sa\.m\.\sPT$/);
    expect(pipe.transform('2027-07-10T10:35:00-07:00', 'America/Vancouver')).toMatch(/^Locked until about 10:35\sa\.m\.\sPT$/);
  });
});
