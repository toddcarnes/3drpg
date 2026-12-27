# 0043: Language Gameplay & In-Character Chat Language Mode

- **Status:** Accepted
- **Date:** 2026-12-26
- **Context / Issue:** [Languages are character-sheet only](https://github.com/toddcarnes/3drpg/issues/115)

## Context

Character creation, level-up, backgrounds, species, merchant training, character sheets, and saves already model the 19 SRD languages, but language knowledge had no runtime effect. This ADR defines the language gameplay contract and implements the first scoped use: server-authoritative in-character chat language mode.

## Decision

### 1. Language-mode chat contract

- `GameChatRequest` accepts an optional `LanguageId`; `GameChatMessageEvent` carries `LanguageId` and `LanguageName`. Existing messages without a language remain unchanged.
- The server validates the language id against composed content (`language_unknown`) and requires the sender's active owned character(s) to know it (`language_not_known`). Sender identity/ownership checks match existing chat authorization.
- Message storage keeps the canonical text and language metadata; every push and history read is tailored per viewer. Senders always see their own text. Recipients (Party players or Whisper recipient) who know the language see the original text with `[Language Name]` styling; recipients who do not know it receive a deterministic unintelligible notice (`(you do not understand <Language Name>)`) and never receive the plaintext in their push or history.
- TUI chat input adds `/language <id|off>` (also `/lang`) to set/clear a per-session language mode; subsequent `/p`, `/w`, or plain messages include the selected `LanguageId`. `/help` and the chat prompt display the mode. Invalid/unknown languages are rejected with local notices; mode resets when leaving the session.
- No save schema migration is required: language knowledge is already persisted on `Character.Languages`; chat remains session-scoped in-memory (ADR 0032).

### 2. Future language surfaces

- Dialogue/merchant language gates, secret-language text surfaces (Thieves' Cant/Druidic), Comprehend Languages/Tongues integration, and overland/NPC language checks can build on the same `Character.Languages` contract and content language ids without changing the chat protocol fields.
- Content/mod authors use existing `Languages` content entries; no new content schema is required for language-mode chat.

## Alternatives Considered

- **Obfuscate plaintext with a cipher:** rejected as the default; an unintelligible notice avoids leaking plaintext and requires no key agreement while still conveying who spoke in which language.
- **Client-side filtering:** rejected; server-authoritative tailoring prevents leaking plaintext in pushes/history to non-knowers or spectators.
- **Persist chat language mode across saves:** rejected; chat is session-scoped and mode is a client presentation preference.

## Consequences

- **Positive:** languages now have an immediate gameplay use in party/whisper roleplay; server/observer filtering is authoritative; SRD secret/rare languages work automatically once known.
- **Trade-offs / Risks:** Players must know/select language ids (help lists `/language`); deeper dialogue gates and spell interactions remain future work.
- **Tests / Verification:** Protocol DTO round-trip/docs updated; server tests verify known vs unknown viewer history/tailoring, sender visibility, unknown language and unknown-language-knowledge rejection; TUI tests cover `/language` parsing, help, formatting, and redraw policy.
