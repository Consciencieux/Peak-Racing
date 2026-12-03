#include "scripting/include/compiler.h"
#include "include/simulator.h"
#include "include/units.h"

#include <algorithm>
#include <array>
#include <cmath>
#include <fstream>
#include <iostream>
#include <memory>
#include <vector>

int main(int argc, char **argv) {
    if (argc != 6) {
        std::cerr << "usage: engine-render <script> <44100 Hz mono PCM impulse> <rpm> <throttle> <output PCM>\n";
        return 1;
    }
    const double rpm = std::stod(argv[3]);
    const double throttle = std::stod(argv[4]);
    es_script::Compiler compiler;
    compiler.initialize();
    const bool compiled = compiler.compile(argv[1]);
    auto definitions = compiled ? compiler.execute() : es_script::Compiler::Output{};
    compiler.destroy();
    auto engine = std::unique_ptr<Engine>(definitions.engine);
    auto vehicle = std::unique_ptr<Vehicle>(definitions.vehicle);
    auto transmission = std::unique_ptr<Transmission>(definitions.transmission);
    if (!engine || !vehicle || !transmission) {
        std::cerr << "Failed to load the engine definitions. See error_log.log.\n";
        return 2;
    }
    std::ifstream impulseFile(argv[2], std::ios::binary | std::ios::ate);
    const auto bytes = impulseFile.tellg();
    if (bytes < 2 || bytes % sizeof(int16_t) != 0) return 3;
    std::vector<int16_t> impulse(bytes / sizeof(int16_t));
    impulseFile.seekg(0);
    if (!impulseFile.read(reinterpret_cast<char *>(impulse.data()), bytes)) return 3;

    engine->calculateDisplacement();
    auto simulator = std::unique_ptr<Simulator>(engine->createSimulator(vehicle.get(), transmission.get()));
    simulator->setSimulationFrequency(engine->getSimulationFrequency());
    auto &synth = simulator->synthesizer();
    auto params = synth.getAudioParameters();
    params.inputSampleNoise = static_cast<float>(engine->getInitialJitter());
    params.airNoise = static_cast<float>(engine->getInitialNoise());
    params.dF_F_mix = static_cast<float>(engine->getInitialHighFrequencyGain());
    synth.setAudioParameters(params);
    for (int i = 0; i < engine->getExhaustSystemCount(); ++i)
        synth.initializeImpulseResponse(impulse.data(), impulse.size(), 0.001f, i);

    engine->getIgnitionModule()->m_enabled = true;
    engine->setSpeedControl(throttle);
    simulator->m_dyno.m_enabled = true;
    simulator->m_dyno.m_hold = true;
    simulator->m_dyno.m_rotationSpeed = units::rpm(rpm);
    engine->getOutputCrankshaft()->m_body.v_theta = -units::rpm(rpm);
    std::array<int16_t, 2048> samples{};
    std::ofstream output(argv[5], std::ios::binary);
    double actualRpm = 0;
    int written = 0;
    for (int frame = 0; frame < 450; ++frame) {
        simulator->startFrame(1.0 / 60.0);
        while (simulator->simulateStep()) {}
        simulator->endFrame();
        synth.renderAudio();
        const int count = simulator->readAudioOutput(samples.size(), samples.data());
        if (frame >= 150) {
            output.write(reinterpret_cast<const char *>(samples.data()), count * sizeof(int16_t));
            written += count;
            actualRpm += std::abs(units::toRpm(engine->getOutputCrankshaft()->m_body.v_theta)) / 300;
        }
    }
    std::cout << rpm << " rpm, " << throttle << " throttle, actual " << actualRpm
              << " rpm, " << written << " samples\n";
    simulator->releaseSimulation();
    engine->destroy();
    return output && written >= 44100 && std::abs(actualRpm - rpm) < rpm * 0.05 ? 0 : 4;
}
