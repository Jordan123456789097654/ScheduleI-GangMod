DRAFT PLACEHOLDER LINES - NOT FINAL
------------------------------------
All lines in dialogue_lines.csv are draft placeholders written to establish
structure, speaker coverage, and context. The user (or collaborator) should
rewrite every line before recording or generating voice audio.

VOICE GENERATOR: TTSMaker (https://ttsmaker.com)
  - Free tier used for this project.
  - Per TTSMaker's site terms at time of writing, free-tier output may be used
    for commercial projects. VERIFY this against the current terms on the site
    before any public release of the mod.
  - No voices imitating real voice actors or any person's actual voice are used.
  - No audio from Schedule I or any other game is used.

FILE FORMAT: dialogue_lines.csv
  Columns: id, speaker, context, line, notes
  - id:       Unique identifier for each line (e.g., friend_001).
  - speaker:  Who speaks the line (e.g., "Friend", "Rival: Iron Wolves").
  - context:  When/where the line triggers in the game.
  - line:     The dialogue text to be spoken.
  - notes:    Branch info (choice_id), trigger conditions, or other flags.
              Branching lines carry a choice_id such as offer_1_a or offer_1_b.
              These IDs match the branching dialogue system in the mod code.

Do not paste real voice actor names, game audio filenames, or any proprietary
audio reference into this file or into dialogue_lines.csv.
