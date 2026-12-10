# TCVP-3618: Dispute source type

Split from TCVP-3480, which will create TCO disputes from JUSTIN with source `JSTN`. The SVN package commits were made under TCVP-3480.

## Goal

The system used to work out where a dispute came from by looking at `ENT_USER_ID`: `'OCCAMORDS'` (the ORDS user the Workflow service connects as) meant a citizen submission, and any other value was a staff user name. Now the source is stored explicitly in `DISPUTE_SOURCE_TYPE_CD` on `OCCAM.OCCAM_DISPUTES` and `TCO.TCO_DISPUTES`, a foreign key to `TCO.TCO_DISPUTE_SOURCE_TYPES`:

| Code | Meaning |
|---|---|
| `CITZ` | Citizen Portal |
| `STAF` | Staff Portal |
| `JSTN` | JUSTIN (not used yet; TCVP-3480) |

The table, the columns and the backfill of existing rows are applied by the database team, not from this repo (see `docs/decisions.md`). Their TCO backfill was wrong and is corrected by a script in our TCO 26.6 tag (see "Backfill correction").

## How disputes are created

- **Citizen:** citizen portal → Workflow `SubmitNoticeOfDisputeConsumer` → `IOracleDataApiService.SaveDisputeAsync`.
- **Staff:** staff portal → Staff `DisputeService.CreateDisputeAsync` → the same `SaveDisputeAsync`.
- **Both then:** oracle-data-api `DisputeService.save` → `ViolationTicketMapper` → ORDS `processViolationTicketPost` → `occam_rest.prProcessViolationTicket` → `occam_violation_ticket.pDisputeSave` → `INSERT OCCAM_DISPUTES`.
- **TCO_DISPUTES** rows are not created through any API. A JUSTIN appearance trigger calls `tco_appearance_data_modify.prCreateDispute`, which reads the OCCAM row and calls `tco_dispute.pDisputeSave`.

## Decisions

- **The services set the source, not the browser.** Workflow sets `CITZ`. Staff always sets `STAF`, ignoring what the client sent. A browser could otherwise claim any source.
- **The source never changes after insert.** Update procedures and update code paths don't write it.
- **TCO copies the source from OCCAM** in `prCreateDispute`, because no caller is involved when that row is created.
- **The source travels as a JSON field, `disputeSourceTypeCd`,** so no ORDS handler changes are needed: the handlers pass `:body_text` straight to PL/SQL.
- **Temporary fallbacks, so the layers can deploy in any order:**
  - OCCAM `pDisputeSave`: when no source is passed, `CITZ` if `NVL(pEntUserId, USER) = 'OCCAMORDS'`, otherwise `STAF`.
  - Staff portal `dispute-source.pipe.ts`: when the API returns no source (null or `UNKNOWN`), it falls back to `createdBy === 'OCCAMORDS'`.
- **Staff portal display:** `CITZ` "Disputant", `STAF` "STAFF (`<ENT_USER_ID>`)", `JSTN` "JUSTIN". First-person versus third-person wording in `jj-count` switches on the source.

## Changes

| Layer | Where | Change |
|---|---|---|
| OCCAM packages | SVN `TCO-API-OCCAM` tag 26.6 (r184820, r185334) | `pDisputeSave` takes `pDisputeSourceTypeCd DEFAULT NULL` with the fallback above; `prProcessViolationTicket` reads it, `prViolationTicket` and the dispute queries return it |
| TCO packages | SVN `TCO-API-TCO` tag 26.6 (r184821, r185335) | `tco_dispute.pDisputeSave` takes it; `prCreateDispute` copies it from OCCAM; `prDisputeGet` returns it |
| TCO data | SVN `TCO-API-TCO` `Scripts/tco_dispute_source_correction.sql`, tag 26.6 (r185925, last in `driver.sql`) | Corrects the backfilled TCO source from OCCAM (see "Backfill correction") |
| oracle-data-api | `DisputeSourceType` enum; `Dispute` and `JJDispute` models; mappers; ORDS specs | Accepts the source on create (`UNKNOWN` or null sent as null, so the DB fallback decides), returns it on reads, ignores it on update |
| .NET | `OracleDataApi.v1_0.json` and clients, `OracleDomainModelMappingProfile`, `SubmitNoticeOfDisputeConsumer`, Staff `DisputeService` | Sets `CITZ` / `STAF` as above |
| Staff portal | `dispute-source.pipe.ts`, `ticket-status`, `jj-dispute`, `jj-count` | Shows the source and picks statement wording from it |

Generated code was updated by hand to match generator output: the staff portal API models (see `src/frontend/README.md`), and the C# clients, checked against an NSwag 14.6.3 regeneration (only the new properties and enums differ, apart from version noise).

## Verification (localdev against DEV, then DEV)

| # | Action | Expected |
|---|---|---|
| 1 | Submit a dispute in the citizen portal | `OCCAM_DISPUTES.DISPUTE_SOURCE_TYPE_CD = 'CITZ'`. Ticket Inbox shows "Request submitted by: Disputant" |
| 2 | Create a dispute in the staff portal | `STAF`. Shows "STAFF (`<USER>`)" |
| 3 | The JUSTIN appearance trigger creates the TCO dispute for each | `TCO_DISPUTES.DISPUTE_SOURCE_TYPE_CD` matches OCCAM. Check the JUSTIN error log: `prReconcileTicketAppearance` swallows errors |
| 4 | Open each in the JJ workspace | "Online Submission Filed by" shows the label; count statements are first person for `CITZ`, third person for `STAF` |
| 5 | Edit and save each dispute (ticket validation, JJ decision) | Source unchanged in both tables |
| 6 | Staff API create with `"disputeSourceType": "CITZ"` | Saved as `STAF` |
| 7 | Older disputes, created before this release | Labels come from the backfilled column |

Tests 1 and 2 also pass through the DB fallback alone; test 6 proves the new code path.

Results (localdev against DEV, 2026-12-10): 1, 2, 5, 6 and 7 pass. 4 passes on older disputes (one `CITZ`, one `STAF`) after the backfill correction. 3 is not run: localdev and DEV have no ARC, so the test disputes never reach JUSTIN, and the `simulateICBCTicketFlow.sql` script can't run as OCCAM or TCO (no execute on `justin_rest` or `justin_vt_interface`).

## Backfill correction

The database team's backfill (TCVP-3564) set `TCO_DISPUTES.DISPUTE_SOURCE_TYPE_CD` from `TCO_DISPUTES.ENT_USER_ID`. That column holds the user that ran the JUSTIN appearance trigger, never `OCCAMORDS`, so every existing TCO dispute became `STAF`. The old rule read the OCCAM dispute's `ENT_USER_ID`. The JJ workspace reads the source from TCO, so online disputes would show "STAFF (OCCAMORDS)" and third-person wording. The OCCAM backfill is correct.

`tco_dispute_source_correction.sql` copies the source from `OCCAM_DISPUTES` through `OCCAM_DISPUTE_ID`. It updates only rows that differ, leaves rows with no OCCAM dispute alone, is safe to re-run, and fails if any rows still differ. It runs last in TCO 26.6, after the database team's changes. In DEV it updated 43 rows, and a re-run updated none. TEST had already run 26.6, so it is being re-run there.

## Follow-up release

Once every layer is deployed everywhere, remove the `ENT_USER_ID` fallback from OCCAM `pDisputeSave` and the `OCCAMORDS` fallback from `dispute-source.pipe.ts`.
