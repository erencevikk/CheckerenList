# Independent product evaluation: CheckerenList v0.3.3

## What the product is meant to be
A free helper app that detects the flight phase, opens the aircraft-specific checklist at the right time and reads the
items in the author's own recorded voice. The pilot can answer by voice, tick by hand, or, for supported items, let the
app verify the item from simulator data. Target: MSFS 2020 and 2024. X-Plane 12 support exists in code; state its status
separately. The app must only READ the simulator (it never moves a cockpit control).

## Your role
Judge it as an experienced desktop-sim pilot (years of use, knows normal procedures, knows the cockpit workload on
IVAO/VATSIM). This is a REVIEW. Do not edit anything.

## Evidence rules
Label every important finding with one of: LIVE SIM (none exists in this package), APP TEST (the real packaged app was
run with example telemetry), HARNESS (the app's real session code driven by a test program with synthetic telemetry),
CODE (you read it), UNVERIFIED (your inference or domain knowledge). Never present a guess as a test result. Success on
one platform or aircraft says nothing about another. If you cannot hear audio or run the app, say so.
Do not call an operator-dependent procedure choice a universal error; if you call a checklist item wrong, name the
aircraft, profile and source you rely on. Do not invent SimVar / L:var / dataref names.

## Package
- src/, tests/, profiles/ (aircraft profiles + checklists/a32x.json, b737.json), samples/ (example telemetry flights)
- evidence/harness_Program.cs: the test program behind the S_*.txt files. READ ITS LIMITS BEFORE TRUSTING OUTPUT:
  one sample per second, a speaker that is never busy, telemetry from samples/fenix-tam-ucus.json (a synthetic flight
  whose switch timings are artificial, e.g. batteries go off 65 s after parking). Its "pilot" answers unreadable items
  every 3 s by voice and skips a readable item that stays unmet for 12 s. "trusted" = the user pressed "works
  correctly" in the app's Signal test; a fresh install has nothing trusted.
- evidence/S_wrong.txt (wrong cockpit position, data faults, PMDG/iFly), S_normal.txt, S_midair.txt (app opened
  mid-flight), S_crash.txt (app dies and a new session starts), S_goaround.txt
- evidence/app_tests_output.txt and evidence/shots/*.png: packaged app, isolated data folder, no simulator
- evidence/audio_levels.txt: measurements of the 199 recorded WAV files (the audio itself is not in the package)
- evidence/voice_recognition.txt: the author's own ANSWER recordings (one clip per answer, studio-like, not a live
  microphone, no radio noise) fed into the app's recogniser
- evidence/whisper.txt: transcription of all recordings by a local speech model, compared with the script

No flight simulator was running. MSFS 2020 and 2024 are installed on the test PC but nothing was tested in them.

## Mandatory scenarios (address each, with evidence)
A. Normal flight cold & dark to shutdown: when does each checklist open; does it talk before the pilot is ready; is a
   stage missing, doubled or out of order; during take-off and approach how often must the pilot look or reach for
   the mouse?
B. Not going to plan: app opened mid-flight; app dies and is restarted mid-flight; go-around and second approach (what
   reopens, can it get back to the right list, can the pilot correct a wrongly detected phase by hand?)
C. False approval: a telemetry-verified item with the control deliberately in the wrong position: held or completed?
   then corrected; same with data lost. Give a table: aircraft | item | real cockpit state | app decision.
D. Voice and online flying: level, pace, gaps; can the pilot pause with one action while ATC talks, repeat the last
   item, resume? misheard / unheard answers?
E. Checklist content: order, challenge/response pairs, terminology; are flow actions and checklist confirmations mixed?
F. First use and recovery: can a new user start the first checklist unaided; wrong microphone, unsupported aircraft,
   lost and restored sim link, app restart. Performance claims only with the measured value and condition.

## Output (write in Turkish)
1. Verdict first: for which simulator, aircraft and mode would you recommend this version today; the biggest problem a
   first-time pilot will meet; release decision: READY / BETA WITH CONDITIONS / CRITICAL FIX NEEDED.
2. Findings ordered by impact, each with: flight phase, pilot action, expected vs observed, cockpit effect, repro
   steps, evidence label, and one sentence "we know it is fixed when ...".
3. Answer: "Would I leave this running on my next flight, and why?"
4. Behaviours that work well and must be kept.
5. Your top five next tasks with pilot benefit and acceptance criterion.
6. What you could NOT assess, and where you think the evidence package itself is flawed or misleading.
