#pragma once

namespace aerosim {

/**
 * Mass, aero, propulsion, and energy constants for the toy vehicle.
 *
 * These are **lumped parameters** (one number stands in for a whole subsystem). Real aircraft
 * use databases and identification; here we keep a handful of knobs for **trade studies** and
 * **Monte Carlo** later (see project docs / MODELING_REQUIREMENTS).
 */
class VehicleParameters {
public:
    /// Vehicle mass [kg] (battery included for simplicity).
    double mass_kg{1.2};

    /// Drag coefficient (dimensionless) multiplied with frontal_area_m2 in drag law.
    double drag_cd{0.8};

    /// Reference area for drag [m²] (effective "flat plate" size — educational, not CAD).
    double frontal_area_m2{0.05};

    /// Air density [kg/m³] (sea-level-ish default; could vary with altitude in an advanced model).
    double air_density_kg_m3{1.225};

    /// Maximum vertical thrust at full throttle [N] (must exceed weight for hover capability).
    double max_thrust_n{20.0};

    /// Total usable electrical energy [J] behind the throttle (very simplified energy bucket).
    double battery_energy_joules{50'000.0};

    /** Peak electrical power draw at full throttle [W] — scales roughly with thrust command. */
    double peak_electrical_power_w{400.0};

    /// Ambient temperature toward which the lumped mass cools [°C].
    double ambient_temperature_c{20.0};

    /// Thermal coupling: how fast motor heat raises `temperature_c` per watt (toy scale).
    double thermal_gain_c_per_w{0.002};

    /// Maps full throttle to maximum **no-load** style RPM (simple linear map in MotorModel).
    double max_motor_rpm{8000.0};
};

} // namespace aerosim
