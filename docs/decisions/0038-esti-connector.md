# ADR 0038: ESTI Connector and remote check-out

Status: superseded by [ADR 0039](0039-connector.md) before release.

## Context

Contractors and office staff away from the office network cannot reach the DB Manager. The office server stays the one record
of its projects.

## Decision

- **ESTI Connector** is a separate application built from the same program. It holds the online link; ESTI and ESTI-Builder
  open the files it saves.
- A remote check-out or check-in is a request row in the online database. The DB Manager reads the requests about every ten
  seconds, applies the same rules as for office users and writes the answer.
- A remote person is a company user whose user name is their online email, which Supabase verifies. No company password goes
  online. Others are refused, contractors included.
- A request is answered once. The Connector removes it when done or after two minutes; the DB Manager drops those over ten
  minutes old.

## Consequences

The DB Manager must be running, signed in online and answering. A project file, up to 20 MB, is online while it is passed on,
and stays there if the Connector closes before collecting it. Projects are not edited in the cloud.