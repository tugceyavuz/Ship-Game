# Multiplayer Island Raid

A small Unity multiplayer co-op prototype: players sail out to sea, board hostile AI ships, fight off armed guards, and haul loot chests back to their boat.

## Gameplay Overview

- Sail a boat as the driver or ride along as a passenger.
- Board AI-controlled ships that patrol the sea.
- Fight AI crew (who flee) and AI guards (who fight back) aboard the ships.
- Open loot chests dropped by cleared ships, or physically pick up and carry chests.
- Collect gold and ammo into a simple inventory.
- Save and load game progress at any time.

## Tech Stack

- **Engine:** Unity 6.3.15
- **Networking:** Netcode for GameObjects (NGO) + Unity Transport
- **Architecture:** Host/Client (also works fully offline in single-player/host-only mode)
- No third-party non-art packages are used.

## Project Structure

```
Scripts/
├── AI/            AI ships, crew, guards, damage/health interfaces, visual tracers
├── Boat/          Drivable boats and the player's boat interaction logic
├── Inventory/     Networked player inventory (items, gold)
├── Loot/          Loot chests and collectible pickups
├── Network/        Host/Client/Server bootstrap and connection UI
├── Player/        Player movement, health, weapon, spawn management
├── Save/          JSON-based save/load system
└── UI/            HUD, pause menu, inventory UI, health bars
```

## Controls

| Action              | Input          |
|---------------------|----------------|
| Move                | W / A / S / D  |
| Look                | Mouse          |
| Sprint              | Shift          |
| Jump                | Space          |
| Fire                | Left Mouse     |
| Reload              | R              |
| Interact / Board    | E  (hold)      |
| Pick up / Drop chest| Right Mouse (Alternate Interact) |
| Toggle Inventory    | Tab            |
| Pause Menu          | Esc            |

## Networking

- Host, Client, and dedicated Server modes are supported via direct IP connection (LAN or port-forwarded internet play).
- Server is authoritative: damage, inventory changes, boat physics, and loot are all validated/processed server-side; clients send input and receive state via `NetworkVariable`/RPCs.

## Running the Project

1. Open the project in Unity 6.3.15.
2. Open the main scene.
3. Press Play, then choose **Host** (or **Client** with a host's IP) from the connection panel.
4. For LAN testing, run one instance as Host and additional instances as Client using the host machine's local IP.

## Save System

Game state (player position, gold, inventory) is saved to a local JSON file (`save.json` in the persistent data path) and can be triggered manually from the pause menu or automatically on player death and disconnection.

