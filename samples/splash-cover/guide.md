---
title: Northlight Gateway Operations Guide
---

# Overview

The Northlight gateway collects readings from field sensors and forwards them to a central archive. It is a small,
silent computer that sits in a weatherproof cabinet, and it is designed to run for months without anyone touching it.
This guide describes how to install it, how to check that it is healthy, and what to do when it is not.

The gateway is fictitious, and so is every number in this document. The text exists only to give the sample cover and
the pages behind it something realistic to carry.

## What the gateway does

Every sensor sends a short message at a fixed interval. The gateway accepts the message, checks it, stamps it with the
time of arrival, and places it in a local queue. A separate sender takes messages from the queue and delivers them in
batches. If the uplink is down, the queue simply grows until the link returns.

- Accepts messages from up to two hundred sensors on one radio channel.
- Keeps at least seven days of readings on its own storage.
- Delivers batches over a cellular or wired uplink, whichever is available.

## Before you begin

You will need the mounting kit, a laptop with a network port, and the credentials supplied with the unit. Work with a
colleague when the cabinet is on a mast or a roof.

# Installation

Mount the cabinet first, then connect the gateway. Connecting power last means that the unit starts with every cable in
place and avoids a long first boot spent searching for a missing antenna.

## Mounting the cabinet

Choose a position that has a clear view of the sensors and shade from direct sun. Avoid the lee side of a large metal
structure, which reflects the radio signal in unpredictable ways.

1. Fix the bracket with four stainless screws.
2. Hang the cabinet and tighten the locking nut.
3. Fit the antenna and point the connector downwards.
4. Seal the cable gland with the supplied grommet.

> A cabinet that is mounted with the cable gland facing upwards will collect rain. Always point it down.

## First start

Connect the laptop to the service port and open the address printed on the label inside the door. The service page
shows the unit serial number, the radio channel, and the state of the uplink. When all three are green, the gateway is
ready for service.

```text
ssh service@192.168.7.1
nl-status --short
```

The status command prints one line per subsystem. A healthy unit prints `ok` for the radio, the queue, and the uplink.

# Operation

Once installed, the gateway needs very little attention. A visit every six months to clean the vents and check the seal
is usually enough.

## Reading the status lights

The front panel has three lights. Steady green means normal operation. A slow flash means the queue is filling because
the uplink is down. A fast red flash means the unit has stopped accepting messages and needs a visit.

## Routine checks

At each visit, look for water inside the cabinet, check that the antenna connector is tight, and compare the queue depth
with the value in the last report. A queue that is much deeper than before points to an uplink problem.

```text
nl-queue --depth
nl-queue --oldest
```

## Updating the firmware

Updates are signed and are installed from the service page. The gateway keeps the previous version and returns to it by
itself if the new version does not start.

# Troubleshooting

Most faults are caused by power, by the antenna, or by the uplink, in that order. Check them in that order.

## The unit does not start

Measure the supply voltage at the terminal. If it is below the minimum on the label, the fault is in the supply and not
in the gateway.

## Sensors are missing

Check that the sensors use the same radio channel as the gateway. A sensor that was moved from another site keeps its
old channel until it is reset.

## The queue keeps growing

Confirm that the uplink light is green. If it is, look at the sender log for repeated errors and contact the archive
administrator with the serial number of the unit.
