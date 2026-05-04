# AeroTestBench — UML & architecture (Mermaid)

This page uses **Mermaid** diagrams you can render in GitHub, VS Code (preview), or many wikis. They describe how the **simulated device**, **test station**, and **REST API** work together. All three are usually separate **processes** on one PC during development.

---

## 1. System architecture

**What this diagram shows:** the main **boxes** (programs and data stores), how **UDP** carries telemetry in one direction, and how **TCP** carries commands to the device from both the **test station operator console** and the **REST API** (each opens its own short-lived TCP connection to the simulator).

```mermaid
flowchart TB
  subgraph DeviceSimulator["Device Simulator (process)"]
    direction TB
    SIM["DroneDeviceSimulator<br/>+ TelemetryGenerator + FaultInjector"]
    TCPSRV["TcpCommandServer<br/>+ CommandProcessor"]
  end

  UDP["UDP telemetry<br/>(JSON per datagram)"]

  subgraph TestStation["Test Station (process)"]
    direction TB
    RECV["UdpTelemetryReceiver"]
    CTRL["TestEquipmentController<br/>+ TelemetryValidator"]
    STORE[("TestResultStore<br/>(in-memory)")]
    TCPCLI["TcpCommandClient"]
    OPUI["OperatorConsole"]
  end

  TCPCH["TCP command channel<br/>(reliable line-based text)"]

  subgraph RestApi["REST API (process)"]
    API["AeroTestBench.Api<br/>POST /commands → device TCP"]
  end

  USER["Operator or integrator<br/>(human / curl / app)"]

  SIM --> UDP
  UDP --> RECV
  RECV --> CTRL
  CTRL --> STORE

  USER --> OPUI
  OPUI --> TCPCLI
  USER --> API

  TCPCLI --> TCPCH
  API --> TCPCH
  TCPCH --> TCPSRV
  TCPSRV --> SIM
```

**In simple terms**

- The **device simulator** pretends to be hardware: it **builds** telemetry and **sends** it over **UDP** so the stream can be fast and “fire and forget.”
- The **test station** **listens** on UDP, **checks** each sample, and **appends** pass/fail rows to the **test results store** (a ring buffer in RAM for demos).
- **TCP** is used for **commands** (start/stop, fault inject, diagnostics) because you want a **reliable** conversation: one line in, one line back.
- The **REST API** does **not** sit in the middle of UDP; it mainly **mirrors** control by forwarding the same style of **TCP lines** to the device when you call **`POST /commands`**.

---

## 2. Class diagram (key runtime types)

**What this diagram shows:** important **classes** and how they **depend** on each other. It is not every file in the repo—only the types you asked for, plus **TestResultStore** because the controller always writes limit-check results there.

```mermaid
classDiagram
  direction TB

  class TelemetryFrame {
    +long Sequence
    +DateTimeOffset TimestampUtc
    +string DeviceId
    +double BatteryPercent
    +double MotorRpm
    +FaultType ActiveFault
  }

  class DroneDeviceSimulator {
    +RunAsync()
  }

  class DeviceFlightStateMachine {
    +CurrentState
    +TryStartArm()
    +TryTakeoff()
    +TryLand()
  }

  class TelemetryRingBuffer {
    +Push(frame)
    +SnapshotNewestFirst(max)
  }

  class MovingAverageTemperatureFilter {
    +Update(rawC)
    +TryRegisterSustainedOverheat(threshold, ticks)
  }

  class UdpTelemetrySender {
    +SendJsonLineAsync(json)
  }

  class UdpTelemetryReceiver {
    +RunAsync()
  }

  class TestEquipmentController {
    +OnTelemetryReceived(frame)
    +NotifyMalformedDatagram(text)
  }

  class TelemetryValidator {
    +ValidateAgainstLimits(frame) TestResult
  }

  class FaultInjectionService {
    +ApplyInjectFaultCommand(args)
    +ClearAllFaultsAndSimulations()
  }

  class TcpCommandServer {
    +RunAsync()
  }

  class TcpCommandClient {
    +SendLineAsync(line)
  }

  class TestResultStore {
    +Add(result)
    +GetRecent()
  }

  DroneDeviceSimulator --> UdpTelemetrySender : sends wire JSON
  DroneDeviceSimulator ..> DeviceFlightStateMachine : reads policy via DeviceRuntimeState
  DroneDeviceSimulator ..> TelemetryRingBuffer : Push history
  DroneDeviceSimulator ..> MovingAverageTemperatureFilter : thermal MA policy
  DroneDeviceSimulator ..> FaultInjectionService : fault / transport hooks
  UdpTelemetryReceiver --> TestEquipmentController : parsed TelemetryFrame
  TestEquipmentController --> TelemetryValidator : validates
  TestEquipmentController --> TestResultStore : stores TestResult
  TcpCommandClient ..> TcpCommandServer : TCP connection peer
  TcpCommandServer ..> DroneDeviceSimulator : same process, shared runtime state
  TelemetryValidator ..> TelemetryFrame : reads
  TestEquipmentController ..> TelemetryFrame : reads
```

**In simple terms**

- **`TelemetryFrame`** is the **payload model**: one snapshot of pretend drone state (numbers + optional fault flag).
- **`DroneDeviceSimulator`** is the **loop** that creates frames and hands JSON to **`UdpTelemetrySender`**, pushes copies into **`TelemetryRingBuffer`**, and evaluates **`MovingAverageTemperatureFilter`** against the fault-layered temperature for sustained thermal policy.
- **`DeviceFlightStateMachine`** (via **`DeviceRuntimeState`**) tracks **BOOTING → … → SHUTDOWN**; **`CommandProcessor`** drives transitions from **`START` / `TAKEOFF` / `LAND` / `STOP`** and fault inject hooks.
- **`FaultInjectionService`** tweaks behavior (fault latch, bad UDP, slow TCP) used by the simulator loop and by **`TcpCommandServer`** when commands are handled.
- **`UdpTelemetryReceiver`** is the bench’s **UDP socket loop**; when JSON parses, it calls **`TestEquipmentController`**.
- **`TestEquipmentController`** asks **`TelemetryValidator`** for a **PASS/FAIL** and saves that in **`TestResultStore`**.
- **`TcpCommandServer`** lives **on the device**; **`TcpCommandClient`** lives **on the test station** (and the API uses a similar pattern internally). They are **peers** over TCP, not a C# inheritance relationship.

---

## 3. Sequence diagram — telemetry flow

**What this diagram shows:** the **happy path** for one valid UDP datagram, from generation on the device through validation and storage on the bench.

```mermaid
sequenceDiagram
  autonumber
  participant Sim as DroneDeviceSimulator
  participant Sender as UdpTelemetrySender
  participant UDP as UDP network
  participant Recv as UdpTelemetryReceiver
  participant Ctrl as TestEquipmentController
  participant Val as TelemetryValidator
  participant Store as TestResultStore

  Sim->>Sim: Generate TelemetryFrame<br/>(drivers + optional fault overlay)
  Sim->>Sender: SerializeWire(frame)
  Sender->>UDP: Send datagram (UTF-8 JSON line)
  UDP->>Recv: ReceiveAsync
  Recv->>Recv: TryDeserialize → TelemetryFrame
  Recv->>Ctrl: OnTelemetryReceived(frame)
  Ctrl->>Val: ValidateAgainstLimits(frame)
  Val-->>Ctrl: TestResult (Pass/Fail)
  Ctrl->>Store: Add(TestResult)
```

**In simple terms**

1. The **simulator** builds a **frame** (think: one row of a spreadsheet for “this moment”).
2. It **serializes** that frame to a **single-line JSON** string and **UDP-sends** it.
3. The **test station** **waits** on its UDP port, **reads** one datagram, and **parses** JSON into the same **`TelemetryFrame`** type.
4. The **controller** runs the **validator** (limits + fault rules) and gets a small **`TestResult`** record.
5. That result is **appended** to the **store** so you can query history or show it in an API/UI.

If JSON is bad, the receiver skips `OnTelemetryReceived` and notifies the controller of a **malformed** datagram instead (not shown in this happy path).

---

## 4. Sequence diagram — command flow

**What this diagram shows:** how a **human operator** (or script) at the test station gets a **text reply** from the device over **TCP**. The same command text can also originate from the **REST API**, which opens its own TCP client to the simulator.

```mermaid
sequenceDiagram
  autonumber
  participant Op as Operator / script
  participant Client as TcpCommandClient
  participant TCP as TCP connection
  participant Srv as TcpCommandServer
  participant Proc as CommandProcessor

  Op->>Client: SendLineAsync("STATUS")
  Client->>TCP: Connect (if needed)
  Client->>TCP: WriteLine command + newline
  TCP->>Srv: ReadLineAsync
  Note over Srv: Optional fault-injection delay
  Srv->>Proc: ProcessLine(line)
  Proc-->>Srv: "STATUS TELEMETRY_ON ARMED" (example)
  Srv->>TCP: WriteLine response + newline
  TCP-->>Client: ReadLineAsync
  Client-->>Op: response string
```

**In simple terms**

1. The **operator** types a **one-line command** (e.g. **`STATUS`**).
2. The **TCP client** makes sure a **connection** exists to the device’s command port, then **writes** the line.
3. The device’s **TCP server** **reads** the line, optionally applies **injected delay** (fault demo), and asks the **`CommandProcessor`** to interpret it.
4. The processor returns a **short text answer** (still plain text, easy to log and script).
5. The server **writes** that answer back; the client **reads** one line and returns it to the operator.

The **REST API** path is the same idea: **`POST /commands`** builds the same **line string** and uses a **small TCP client service** to talk to **`TcpCommandServer`**, then logs the exchange.

---

## 5. State machine — simulated device flight states

**What this diagram shows:** the **finite state machine** carried by **`DeviceFlightStateMachine`** (C#) with the same states mirrored in **`aerotb::embedded::DeviceStateMachine`** (C++ teaching library). Commands are the main external transitions; watchdog and thermal policy can force **SAFE_MODE**.

```mermaid
stateDiagram-v2
  [*] --> Booting
  Booting --> Idle : first control tick completes
  Idle --> Armed : START
  Armed --> Flight : TAKEOFF
  Flight --> Armed : LAND
  Flight --> SafeMode : watchdog / sustained thermal / INJECT LOW_BATTERY (airborne)
  Armed --> SafeMode : watchdog / INJECT LOW_BATTERY
  Flight --> Fault : INJECT MOTOR_FAILURE
  Armed --> Fault : INJECT MOTOR_FAILURE
  Fault --> Idle : CLEAR_FAULTS / RESET_FAULTS
  SafeMode --> Idle : CLEAR_FAULTS / RESET_FAULTS
  Shutdown --> Idle : CLEAR_FAULTS / RESET_FAULTS
  Booting --> Armed : START (TCP before first tick)
  Armed --> Shutdown : STOP
  Flight --> Shutdown : STOP
  Idle --> Shutdown : STOP
  Fault --> Shutdown : STOP
  SafeMode --> Shutdown : STOP
```

**In simple terms:** the simulator behaves like many **embedded products** that only allow certain actions in certain **modes**. **`STOP`** always drives a clean **shutdown** path for demos; **`CLEAR_FAULTS`** / **`RESET_FAULTS`** is the “bench recycle” that brings the FSM back to **Idle** from **SafeMode**, **Fault**, or **Shutdown**.

---

## 6. Sequence diagram — fixed-period control loop (device)

**What this diagram shows:** one **tick** of the **`DroneDeviceSimulator`** loop: HAL reads, fault overlay, **moving-average thermal** policy, optional UDP send, **ring buffer** history, and **watchdog** bookkeeping.

```mermaid
sequenceDiagram
  autonumber
  participant Loop as DroneDeviceSimulator
  participant WD as ControlLoopWatchdog
  participant HAL as HAL drivers (accel/GPS/battery/motor)
  participant FI as FaultInjector
  participant Filt as MovingAverageTemperatureFilter
  participant FSM as DeviceFlightStateMachine
  participant Ring as TelemetryRingBuffer (100)
  participant UDP as UdpTelemetrySender

  Loop->>WD: EvaluateAtIterationStart(now)
  alt silence > 100 ms
    Loop->>FSM: ForceSafeModeFromWatchdog()
  end
  Loop->>HAL: Read() each driver
  HAL-->>Loop: samples
  Loop->>FI: ApplyActiveFault(healthy frame)
  FI-->>Loop: wire frame
  Loop->>Filt: Update(temperature)
  Loop->>Filt: TryRegisterSustainedOverheat(80°C, 5 ticks)
  alt sustained overheat in Flight
    Loop->>FSM: ForceSafeModeFromThermalPolicy()
  end
  Loop->>Ring: Push(frame)
  Loop->>UDP: SendJsonLineAsync (when enabled)
  Loop->>WD: MarkIterationComplete(now)
  Loop->>FSM: NotifyControlLoopTickCompleted()
```

**In simple terms:** this is a **soft real-time** teaching loop: work is bounded, timing is **best-effort** under the .NET thread pool, but the **watchdog** and **filters** are the same **ideas** you would document for firmware reviews.

---

## Notes

- **`AeroTestBench.Api`** keeps **in-memory** bench state for demos; UDP telemetry still flows **device → test station**, not through the API unless you add ingestion or push paths later.
- Extend these diagrams when you add persistence, auth, or a shared message bus.
