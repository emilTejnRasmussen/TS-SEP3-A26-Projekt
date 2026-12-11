# Oprettelse af testdatabase

EventServer bruger PostgreSQL til integrationstests. For at undgå at testene påvirker den almindelige udviklingsdatabase, anvender vi en separat database:

- `kin_events` – almindelig udvikling.
- `kin_events_test` – integrationstests.

Begge databaser ligger i den samme PostgreSQL-container (`event-db`).

## 1. Start PostgreSQL-containeren

Åbn en terminal i `Backend/EventServer` og kør:

```powershell
podman compose up -d event-db
```

Dette starter PostgreSQL-containeren, hvis den ikke allerede kører.

## 2. Opret testdatabasen

Åbn en PostgreSQL-terminal inde i containeren:

```powershell
podman exec -it event-db psql -U kin_event -d kin_events
```

Opret derefter testdatabasen:

```sql
CREATE DATABASE kin_events_test;
```

Afslut PostgreSQL-terminalen:

```sql
\q
```

**Bemærk:** Testdatabasen skal kun oprettes én gang. Hvis den allerede eksisterer, skal kommandoen ikke køres igen.

## 3. Kontrollér databasen

Kør følgende kommando i PowerShell:

```powershell
podman exec -it event-db psql -U kin_event -d kin_events -c "\l"
```

Kontrollér, at både `kin_events` og `kin_events_test` fremgår af listen.

## 4. Testkonfiguration

Integrationstestene anvender `application-test.properties` under `src/test/resources/`.

Konfigurationen skal pege på testdatabasen:

```properties
spring.datasource.url=jdbc:postgresql://localhost:5433/kin_events_test
spring.datasource.username=${EVENT_DB_USER}
spring.datasource.password=${EVENT_DB_PASSWORD}

spring.jpa.hibernate.ddl-auto=create-drop
```

## Vigtigt

- Testene skal altid anvende `kin_events_test` og aldrig `kin_events`.
- Der skal ikke oprettes en ekstra PostgreSQL-container.
- Testdatabasen ligger i samme PostgreSQL-container som udviklingsdatabasen.
- `create-drop` betyder, at Hibernate opretter og sletter databaseskemaet i forbindelse med testkørslen.
- Slet eller nulstil ikke Docker-volumen `event-db-data`, da den også indeholder udviklingsdatabasen.