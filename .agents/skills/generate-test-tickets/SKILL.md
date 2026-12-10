---
name: generate-test-tickets
description: Generate violation ticket images for testing, with themed fictional disputants and a reserved ticket number prefix. Use when a developer needs a ticket image to upload in the citizen portal, or wants to set up or change their test ticket theme.
---

# Generate test tickets

Each developer gives their test disputants a **theme**: a fictional setting (a TV series, a novel) whose characters become the people on the tickets, with themed made-up street names in real BC cities. Each theme owns a **reserved prefix**, so ticket numbers never collide with real tickets or with other developers' test tickets, and a disputant's name shows at a glance whose test data it is.

- **Shared (in the repo):** this procedure and the prefix registry, [reserved-prefixes.md](reserved-prefixes.md).
- **Personal (git-ignored):** the developer's theme file, `.local/ticket-gen/themes.md`. It holds their people, streets, cities, and the last ticket number used for each prefix. Its layout is under "Theme file" below.

## Generate a ticket

1. **Read the theme file.** Take the next unused person from the theme the developer asked for, or from any theme if they didn't say. If there is no theme file, set one up first (next section).
2. **Take the next ticket number:** the theme's prefix followed by 8 digits, one more than the last used. Skip any number listed as a collision.
3. **Build the ticket values** to pass the citizen portal's OCR checks (`src/backend/TrafficCourts/Citizen.Service/Validators/`):
   - Ticket number matches `^[AB][A-Z]\d{8}$`.
   - Driver's licence: province `BC` and 7 digits. Anything else is flagged for staff review.
   - Address: a themed street with a house number, a BC city, province `BC`, and a postal code that starts with that city's real three-character prefix.
   - Act: tick only `offenseIsMVA` (or `offenseIsMVAR`). Any other act fails the ticket.
   - 1 to 3 counts. Take each section from an `MVA` or `MVR` row of `tools/ticket-generator/src/main/resources/data/statutes.csv`, because the portal looks every section up. Use the row's description. The amount is a whole-dollar number.
   - Date of service: within the last 30 days (a future date is also accepted). The violation date is on or before it, and the violation time is `HH:MM`.
   - Hearing location: a BC courthouse city.
   - Everything else (vehicle, officer, detachment): plausible values, themed where it fits.
4. **Generate the image** on VPN with the deployed generator, VT2 form, writing style 1 to 8:
   ```bash
   curl -sS -o <image> -H 'Content-Type: application/json' -d @<values.json> \
     'https://ticket-gen-0198bb-tools.apps.silver.devops.gov.bc.ca/generate/v2?writingStyle=<1-8>'
   ```
   The request fields are in `tools/ticket-generator/README.md` and the `model/` classes. Save it as `.local/ticket-gen/images/<ticket number>-<Given>-<Surname>.png`, then view it to check that the values printed where expected.
5. **Record it** in the theme file: the ticket number in the person's "Used" column, and the new last number for the prefix.

Done when the image is saved, viewed, and recorded, and the developer has its path, ticket number, and name.

If the developer reports that a ticket number already exists, record it as a collision for that prefix and generate the ticket again with the next number.

## Set up or change a theme

1. Agree the theme with the developer, then pick an unreserved prefix starting with `B` (`A` prefixes look like real handwritten tickets) and add it to [reserved-prefixes.md](reserved-prefixes.md). The prefix change goes into the repo. The theme name may stay out of it.
2. Build the theme file from published character lists. Keep people with a given name and a surname, spelled in plain ASCII so OCR reads them.

### Theme file

`.local/ticket-gen/themes.md`, one section per theme:

- **Theme and prefix**, with the last number used and any collisions.
- **People:** given name, surname, a short note, and a "Used" column of ticket numbers.
- **Streets:** made-up street names that fit the theme.
- **Cities:** BC cities with their real postal code prefixes (shared by all themes).
