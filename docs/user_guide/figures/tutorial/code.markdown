# Watering Log

The helper who waters the trees records the work in a small log file. The log is plain text, so it can be kept in the
shed and copied into the notes at the end of the week.

## Keeping the Log

Write one entry for each visit, with the date, the row, and the minutes that the water ran. The example shows the
format of the file:

```yaml {caption="One week of the watering log" highlight="3"}
# Watering log, week 21
- date: 2026-05-25
  row: A
  minutes: 40
  note: "Dry soil, ties checked"
- date: 2026-05-27
  row: B
  minutes: 35
  note: "Rain in the morning"
```

### Reading the Log

A long dry spell shows up as many short gaps between entries. When a row has no entry for ten days, water it before
anything else.

::: note
Water early in the morning. A tree that is watered in the heat of the day loses much of the water to the air.
:::
