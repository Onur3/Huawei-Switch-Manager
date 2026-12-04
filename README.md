# Huawei Switch Manager

A modern Windows desktop management console for Huawei switches.

Huawei Switch Manager is a **.NET 10 / WPF** application focused on secure switch administration, operational visibility, port management, diagnostics, monitoring, and day-to-day network operations from a single interface.

> **Primary development target:** Huawei CloudEngine S5700 / S5735-L-V2 family running Huawei YunShan OS / VRP V600.

---

## Overview

Huawei Switch Manager was built to make daily Huawei switch administration faster and safer without requiring every operation to be performed manually from a terminal.

The application combines:

- Port management
- Physical switch visualization
- VLAN and PoE visibility
- MAC address tracking
- LLDP neighbor discovery
- ARP / MAC / port correlation
- SNMP inspection
- AAA / user inspection
- Active session monitoring
- Web Manager inspection
- SSH inspection
- Security auditing
- STP / LACP visibility
- Config backup and diff
- Audit logging
- Integrated CLI terminal

The interface is designed for daily IT and network operations while preserving direct CLI visibility whenever configuration changes are made.

---

# Key Features

## Port Management

Choose a saved device in the sidebar and select **Connect**. Use **Add device**
to enter a name, address, and SSH port. Search by interface, PVID, or description
with **Ctrl+F**, or filter ports by link state. The **Table** and **Front panel**
tabs share the same filters. Select a port to see its status, traffic, and
configuration in the inspector. The sidebar opens System Checks, Operations
Center, and the CLI terminal. Use **Command output** to inspect switch responses.

The main workspace provides a port overview.

| Information | Description |
|---|---|
| Interface | Physical interface name |
| Physical state | Link up / down |
| Protocol state | Protocol status |
| Link type | Access / trunk |
| PVID | Port VLAN ID |
| Allowed VLANs | Trunk VLAN membership |
| PoE state | PoE enabled / disabled / status |
| PoE power | Current PoE consumption |
| Description | Interface description |
| RX traffic | Current receive traffic |
| TX traffic | Current transmit traffic |
| MAC count | Number of learned MAC addresses |

Supported port actions include:

- Enable / disable port
- Change access VLAN
- Configure trunk VLANs
- Change interface description
- Enable / disable PoE

Configuration operations are never executed silently.

---

## Physical Switch View

The application includes an interactive front-panel style switch view.

A port card can display:

```text
┌────────────────┐
│ GE0/0/8     ●  │
│ VLAN 23        │
│ ↓ 18.0 Mbps    │
│ ↑ 3.0 Mbps     │
│ 2 MAC   ⚡7.4 W│
└────────────────┘
```

Selecting a port in the visual switch panel also selects the corresponding port in the detailed port table.

This provides both:

- Fast visual inspection
- Detailed tabular management

---

# System Checks

The **System Checks** workspace provides read-only inspection of management and security services.

## Overview

The summary page automatically checks:

- Web Manager
- Active sessions
- AAA users
- SSH / STelnet
- SNMP

Detailed panels use query caching to avoid sending duplicate commands to the switch unnecessarily.

---

## Active Sessions

Shows users currently connected to the switch.

Example source commands:

```text
display users
display user-interface
```

Information may include:

- Session interface
- Session type
- Source address
- Username
- Privilege level
- Authentication method
- Idle time

---

## Users & AAA

Displays configured management accounts and their permissions.

Information includes:

- Username
- Privilege level
- AAA service types
- SSH access
- HTTP / Web access
- SSH authentication type
- SSH service type
- Access limits

Example source commands:

```text
display current-configuration configuration aaa
display ssh user-information
```

---

## Web Manager

Displays Web Manager configuration and active web sessions.

Example commands:

```text
display web-manager configuration
display web-manager users
```

Information may include:

- Enabled / disabled state
- HTTPS port
- HTTP forwarding
- Timeout
- Maximum users
- CAPTCHA
- IP lock policy
- Current web sessions

---

## SSH

Displays SSH / STelnet service configuration.

Example commands:

```text
display ssh server status
display ssh user-information
```

---

# SNMP

SNMP inspection includes both service state and SNMPv3 security information.

The application can display:

- SNMP agent state
- SNMP versions
- SNMPv3 users
- SNMP groups
- Authentication method
- Privacy / encryption method
- Engine ID
- ACL
- Read view
- Write view
- Notify view
- Target hosts

Example commands:

```text
display snmp-agent sys-info
display snmp-agent community
display snmp-agent usm-user
display snmp-agent group
display snmp-agent target-host
```

Sensitive SNMP values are not intentionally exposed in application logs.

---

# MAC Address & Port Tracking

Use **Find MAC across switches** to search all saved profiles in one operation.
Enter a MAC address such as `00:11:22:33:44:55`. The results show every matching
switch, VLAN, learned port, and entry type. **Device statuses** distinguishes a
verified miss from a device that could not be searched. To supply credentials
or approve an unverified SSH key once, select the device and use **Search selected
device**. The bulk search uses saved credentials and verified host keys, with up
to three independent SSH sessions at a time.

The MAC tracking view displays learned MAC addresses and their current switch ports.

Information includes:

- MAC address
- VLAN
- Learned port
- Entry type
- First seen time
- Last seen time
- Previous port
- Tracking status

If the same MAC is later detected on another port, the application can record a movement event such as:

```text
GE0/0/8 → GE0/0/17
```

The tracking mechanism is read-only and does not modify the switch MAC table.

---

# LLDP Neighbor Discovery

LLDP neighbor information can be displayed with:

```text
display lldp neighbor
```

or supported fallback commands.

Information may include:

- Local interface
- Neighbor device name
- Neighbor interface
- Chassis ID
- Management address
- Device capabilities
- Expiration time

---

# ARP + MAC + LLDP Correlation

The Operations Center can correlate multiple switch data sources to answer:

> Which device is connected to which port?

The application combines:

- ARP table
- MAC address table
- LLDP neighbors

and can present:

```text
IP Address
MAC Address
VLAN
Switch Port
ARP Interface
LLDP Device
LLDP Port
```

---

# Operations Center

The Operations Center provides a broader operational view of the connected switch.

Available panels include:

- Dashboard
- Device Discovery
- Physical Switch
- Port Health
- STP / LACP
- Security Audit
- Config / Backup
- Audit Log

Most secondary panels use **lazy loading**.

A panel only queries the switch when it is opened or explicitly refreshed.

This reduces:

- SSH command volume
- UI startup time
- Unnecessary switch load

---

# Port Health

Port health analysis can inspect interfaces from a combined interface output instead of sending one command per port.

Possible metrics include:

- Link state
- RX rate
- TX rate
- Input errors
- Output errors
- CRC errors
- Discards
- Health status

This approach is designed to minimize the number of switch queries.

---

# STP / LACP

## STP

Example command:

```text
display stp brief
```

Possible information:

- Interface
- STP role
- STP state

## Eth-Trunk / LACP

Example command:

```text
display eth-trunk
```

Possible information:

- Eth-Trunk
- Working mode
- Member interface
- Member state

---

# Security Audit

The Security Audit panel evaluates selected management-plane settings and produces findings.

Severity levels can include:

```text
INFO
WARNING
CRITICAL
```

Checks may include:

- Web Manager enabled
- SSH enabled
- Telnet exposure
- SNMPv1 / SNMPv2 community configuration
- SNMPv3 availability
- High privilege local users
- VTY configuration

The audit view is intended as an operational aid and not as a substitute for a formal security assessment.

---

# Integrated CLI Terminal

Huawei Switch Manager includes an integrated CLI terminal using the active SSH session.

Read-only commands can be executed directly.

Examples:

```text
display version
display interface brief
display vlan
display mac-address
display arp
display lldp neighbor
ping 10.100.23.1
```

Commands outside the direct diagnostic allowlist require confirmation. The terminal accepts one command at a time. The plain `save` command uses the configuration save workflow.

This preserves the safety model even when using the integrated terminal.

---

# Configuration Safety

Configuration safety is a core design principle.

Before a configuration-changing operation is executed:

1. The application generates the Huawei CLI commands.
2. The exact commands are displayed to the user.
3. Explicit user approval is required.
4. Commands are executed only after confirmation.
5. Configuration changes are tracked.
6. The application can ask whether the configuration should be saved.

Example:

```text
system-view
interface GE0/0/8
port default vlan 23
quit
```

The user sees the command plan before it is executed.

---

# Config Save

The application tracks whether configuration changes were made during the current session.

Configuration can be saved manually. The application checks for a completed CLI
response and an explicit success message before clearing the unsaved state. A
rejected or interrupted command plan can leave partial changes on the device.

On application exit, the user can also be asked whether the current switch configuration should be saved.

---

# Config Backup & Diff

The Operations Center supports local configuration backup.

Example generated backup filename:

```text
SW04-Orme_10-100-23-14_20260820_173000.cfg.txt
```

Features include:

- Read running configuration
- Create local backup
- Compare configuration snapshots
- Display added / removed lines

Runtime backups should not be committed to Git.

---

# Audit Log

Configuration-related activity can be written to a local audit log.

| Field | Description |
|---|---|
| Time | Operation time |
| Switch | Switch name |
| User | SSH username |
| Action | Operation performed |
| Commands | CLI command plan |
| Result | Success / failure |
| Config changed | Whether config changed |
| Saved | Whether config was saved |

Passwords are not written to the audit log.

---

# Credential Security

The first connection to a profile asks you to verify the switch's SHA-256 SSH
host key fingerprint against a trusted source. The approved fingerprint is
saved with the profile. A subsequent mismatch blocks the connection. After a
verified host key rotation, create a new profile to approve the replacement
fingerprint.

Saved credentials are stored using **Windows Credential Manager**.

The application does not intentionally store passwords in:

- JSON configuration
- Source code
- Audit logs
- Switch profile files
- Plain-text configuration files

Switch metadata such as name, IP address and SSH port can be stored separately from credentials.

The user can remove the stored credential without deleting the switch profile.

---

# Switch Profiles

Switch profiles can include:

```text
Name
IP Address
SSH Port
```

Deleting a switch profile also removes its saved Credential Manager entry.

If the switch being deleted is currently connected, the application:

1. Checks for unsaved configuration.
2. Offers to save if required.
3. Disconnects SSH.
4. Removes the stored credential.
5. Deletes the switch profile.

---

# Localization

The application currently supports:

- Turkish
- English

Initial language follows the Windows UI language:

```text
Turkish Windows UI  → TR
Other UI languages  → EN
```

Language can also be changed manually while the application is running.

---

# Performance Architecture

Huawei Switch Manager is designed to avoid unnecessary switch queries.

## Full port snapshot

The main port view is considered critical and loads the complete port dataset.

Typical sources:

```text
display interface brief
display port vlan
display interface description
display poe power-state
display poe power
display mac-address
display interface
```

## Lazy-loaded secondary panels

Secondary areas are loaded only when viewed.

Examples:

```text
SNMP
AAA
Security Audit
LLDP
STP
LACP
Config
```

## Query Cache

Read-only command results can be cached for short periods.

Fast-changing data uses shorter cache durations, while configuration data can use longer cache durations.

This helps reduce repeated SSH traffic.

---

# Technology

| Component | Technology |
|---|---|
| Platform | Windows |
| Framework | .NET 10 |
| UI | WPF |
| Language | C# |
| SSH | SSH.NET |
| Credential storage | Windows Credential Manager |
| Architecture | Desktop / SSH-based management |

---

# Requirements

- Windows 10 / Windows 11
- .NET 10 Desktop Runtime
- Network access to the switch
- SSH enabled on the Huawei switch
- Valid Huawei switch credentials

The application currently focuses on Huawei VRP / YunShan OS switch families.

Command availability may differ between:

- VRP versions
- YunShan OS versions
- CloudEngine models
- S5700 / S5735 variants

---

# Build

Clone the repository:

```bash
git clone https://github.com/YOUR_USERNAME/HuaweiSwitchManager.git
cd HuaweiSwitchManager
```

Restore dependencies:

```bash
dotnet restore
```

Build:

```bash
dotnet build -c Release
```

Run:

```bash
dotnet run
```

Run the offline regression checks:

```bash
dotnet run --project Tests/Regressions.csproj -c Release
```

Or open:

```text
HuaweiSwitchManager.csproj
```

with Visual Studio.

---

# Recommended `.gitignore`

```gitignore
bin/
obj/
.vs/
.vscode/
.idea/

Debug/
Release/
x64/
x86/

*.user
*.suo
*.log

Backups/
audit.jsonl
switches.json

Thumbs.db
.DS_Store
```

Credentials are stored in Windows Credential Manager, but runtime files should still be excluded from version control.

---

# Tested / Primary Target

Primary development target:

```text
Huawei CloudEngine S5735-L24P4S-A-V2
Huawei YunShan OS
S5700 V600R022C01SPC500
```

Other Huawei switches may work if their CLI output is compatible, but parsers may require model/version-specific adjustments.

---

# Project Status

The project is under active development.

Current focus areas:

- Stable Huawei V600 parsing
- Production-ready error handling
- Port health
- Security visibility
- Network discovery
- Performance optimization
- Safe configuration workflows
- Professional desktop UX

---

# Roadmap

Planned / potential additions:

- Multi-switch health dashboard
- Background health checks
- Traffic history charts
- Port utilization graphs
- Link flap tracking
- Alarm center
- Log timeline
- PoE budget dashboard
- VLAN matrix
- Port profiles
- Interactive LLDP topology
- Network topology graph
- Advanced config diff
- Config restore workflow
- Exportable health reports
- Searchable command center
- CLI command history
- CLI autocomplete
- Favorite CLI commands
- Additional Huawei model profiles

---

# Security Notice

This software performs network administration operations.

Use it only on systems and switches you are authorized to manage.

Before production use:

- Validate commands against your Huawei model and software version.
- Test configuration actions in a controlled environment.
- Maintain current configuration backups.
- Restrict management access with appropriate VLANs and ACLs.
- Prefer SSH and SNMPv3 for management-plane access.
- Review privilege levels assigned to administrative users.

---

# Contributing

Issues and pull requests are welcome.

When reporting Huawei CLI parsing problems, include:

```text
Switch model
Software / VRP / YunShan version
Command executed
Relevant sanitized command output
Expected result
Actual result
```

Do not include:

- Passwords
- SNMP secrets
- Private keys
- Sensitive production credentials

---

# License

Choose a license before publishing publicly.

Common options:

- MIT
- Apache-2.0
- GPL-3.0

For a closed/internal project, keep the repository private and add your organization's preferred license or usage notice.

---

## Disclaimer

Huawei Switch Manager is an independent management utility and is not an official Huawei product.

Huawei and CloudEngine are trademarks of their respective owners.
