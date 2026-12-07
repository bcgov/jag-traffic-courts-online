# TCVP-3616: PROD incident 2026-12-07, staff-api pod hung (thread pool starvation)

## Files

- `staff-api-lzwzz-2026-12-07_Sanitized.log`: log of pod `traffic-court-online-staff-api-54b5b98984-lzwzz` from its last restart (Dec 2, 9:14 PM) up to its deletion on Dec 7. NoticeOfDisputeGuid values are replaced with `dispute-guid-N`, numbered consistently through the file. Log times are UTC−7, the same clock the OpenShift console showed. Proof: the Dec 4 expired-token entry logged at 16:42:06 reports a current time of 23:42:06 UTC. The "As of" values in the Kestrel warnings are UTC.

## Timeline (log time, UTC−7)

| When | What |
|---|---|
| Dec 2, 8:01 AM | Three staff-api pods created (ReplicaSet `54b5b98984`) |
| Dec 2, 9:14 PM | `-lzwzz` container killed, exit 137 (SIGKILL: OOM or failed liveness probe), restarted. The other pods have 3 and 4 restarts |
| Dec 4, 11:57 AM–3:48 PM | Five bursts of `Could not authorize user due to an error` (KeycloakAuthorizationHandler), 4–18 at a time |
| Dec 4, 3:49 PM | First thread pool starvation warning (2.4 s heartbeat), written ~50 min later at 4:42 PM. At 4:42 PM: Redis (FusionCache distributed) set of `dispute-list-items` cancelled, and a request rejected because its token had expired 48 min earlier (it waited that long) |
| Dec 6–7 overnight | RSI/ICBC maintenance outage. Nothing logged by this pod, and no RSI or Keycloak token refresh failures |
| Dec 7, 9:44 AM | Last normal request logged |
| Dec 7, 9:54 AM | Starvation: 6.8 s heartbeat |
| Dec 7, ~10:02–10:35 AM | Starvation: **33 min 44 s** heartbeat stall. The pod was effectively frozen |
| Dec 7, 10:44 / 10:52 AM | Starvation: 10.8 s, 8.5 s. Each warning written 6–8 min after its "As of" time |
| Dec 7, morning | VTC staff report PROD down. Pod at 0.500 cores (CPU limit) and 509 MiB; the other two pods at 0.002 cores |
| Dec 7, ~11:08 AM | Logs downloaded, pod deleted, replacement 1/1 Ready |

## Findings

- All pods showed Running and Ready while `-lzwzz` could not serve requests. The probes did not detect the hang.
- The RSI/ICBC outage does not show in this pod's log and looks coincidental.
- The two healthy pods were idle, so requests (or users) were concentrated on the hung pod.
- Cause of the starvation is unknown. Candidates: sync-over-async blocking on an outbound call (Keycloak authorization, ORDS, Redis) and CPU throttling at the 0.5-core limit keeping it from recovering. A thread dump was not captured.

- After the restart, the other two staff-api pods (`-xjgm2`, `-zb26t`) showed no thread pool starvation warnings, and the replacement pod started cleanly. The problem was confined to `-lzwzz`.

## Outcome

- VTC staff confirmed the Staff Portal is working again after the pod restart (Dec 7).
- The 512Mi limit is long-standing, and hangs have not been regular, so this looks like an anomaly near the edge rather than a steady failure. Decision: raise the staff-api memory limit anyway, for headroom.
- Planned change, in TCVP-3617 (linked) for release 2.32 (not a hotfix): `gitops/charts/traffic-court-prod-values.yaml` staff-api memory limit 512Mi → **1Gi**, request 256Mi → **512Mi** (pods use about 470 MB under daytime load). CPU unchanged.
- Quota check (`compute-long-running-quota`, Dec 7): it caps only requests. requests.memory 22764Mi used of 64Gi; the change adds 768Mi. requests.cpu 7881m of 16; pods 53 of 100.

## Memory history (Dec 6–7, 1-day view)

Query: `sum by (pod) (container_memory_working_set_bytes{namespace="0198bb-prod", container="staff-api"})`. Limit is 512Mi = 536,870,912 bytes.

- Overnight, all pods sat flat at about 350–380 MB (idle).
- From about 7:30 AM, when staff start work, all pods jumped to about 470 MB and then swung between 170 and 480 MB, a sign of heavy garbage collection.
- `-lzwzz` rose to about 530 MB (about 99% of the limit) by about 9:30 AM and stayed flat there until it was deleted. That matches the starvation from 9:54 AM.
- Shortly after the restart: `-xjgm2` 449 MB (84%), `-zb26t` 453 MB (84%), and the new pod `-qnj6h` already 482 MB (**90%**) within minutes of starting.
- This supports the memory theory: the pods need about 470 MB under normal daytime load, against a 512Mi limit.

## Leads from code and config

- **Memory at the limit.** PROD staff-api limits are 500m CPU and **512Mi memory** (`gitops/charts/traffic-court-prod-values.yaml`). The hung pod was at 509 MiB. .NET caps its GC heap below the container limit, so a pod near 512Mi spends its CPU on garbage collection. At a 0.5-core limit that leaves almost nothing for request threads, which matches the starvation plus CPU pinned at 0.5. Exit code 137 (SIGKILL) on earlier restarts also fits being killed for memory. Unconfirmed: memory history and the restart reason are needed.
- **Every pod holds every dispute in memory.** `DisputeService.GetCachedDisputesAsync` caches the result of `GetAllDisputesAsync(null, null)` (all disputes, no filter) for 5 minutes under `oracle:v1:all:dispute-list-items`, in-process (FusionCache L1) and in Redis. This grows with the dispute count, and rebuilding it allocates the whole list again. It is the likely main consumer of memory.
- **No health probes for staff-api.** The traffic-court-online chart defines probes only for oracle-data-api. "Ready 1/1" for staff-api means only that the container started, so OpenShift cannot detect or restart a hung pod.
- **Authorization error logs lose the detail.** `KeycloakAuthorizationHandler.LogErrorAsync` passes the status code and error, but the message template has no placeholders, so the console output shows only "Could not authorize user due to an error".
- `TokenRefreshService.RefreshAccessToken` blocks a thread-pool thread with `task.Wait()` (sync-over-async) on each token refresh. It is minor, but it adds to starvation when the pool is already short.

## Open questions

- What killed the containers since Dec 2 (OOMKilled or liveness)? Check events or `oc describe pod`.
- Does the route or service use sticky sessions, which would pin users to one pod?
- What do the Keycloak authorization errors wrap? The log line has no exception attached.
