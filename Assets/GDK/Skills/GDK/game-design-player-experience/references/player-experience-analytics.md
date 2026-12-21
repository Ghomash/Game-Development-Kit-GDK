# Player Experience Analytics

Analytics should answer a design question. Do not collect everything or treat a metric as proof of enjoyment.

## Metric families
- Comprehension: tutorial completion, first-action success, time-to-understand.
- Control: input-to-response latency, missed inputs, movement failure.
- Challenge: success rate by encounter, failure cause, retry count, checkpoint return.
- Feedback: cue detection, incorrect interpretation, audio masking.
- Progression: milestone reach, unlock usage, economy inflow/outflow.
- Experience: short post-session ratings for clarity, agency, challenge, satisfaction, fatigue.
- Technical: frame time, memory, audio voice count, active VFX count, crash/error rate.

## Interpretation warnings
- High playtime can mean enjoyment or confusion/grind.
- High retry rate can mean mastery motivation or unfair difficulty.
- Low completion can mean low interest, inaccessible design, or a long session.
- High reward claim rate does not prove reward value.
- Return frequency is not a standalone quality metric.

## Instrumentation contract
For each event define name, purpose, trigger, properties, privacy basis, sampling, retention, and how the result changes a design decision. Minimize personal data. Prefer aggregate and opt-in research where appropriate.

## Pair behavior with voice
Combine behavioral signals with observation and non-leading player interviews. Ask what players thought was happening and why they acted as they did.

## Report format
Question → data source/method → result → limitations → plausible explanations → next experiment. Do not state causal conclusions from correlation alone.
