"""Build the pinned Engine Sim core in a temporary directory and record the Road GT bank."""

from array import array
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import math
import os
import re
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory
import wave

UPSTREAM = "85f7c3b959a908ed5232ede4f1a4ac7eafe6b630"
RPM = (700, 1500, 2750, 4250, 6500)
RATE = 44_100
CYCLES = 16
BINS = 128


def run(*command, **options):
    return subprocess.run(command, check=True, **options)


def replace(path, old, new):
    contents = path.read_text()
    if old not in contents:
        raise ValueError(f"Unexpected upstream source: {path}")
    path.write_text(contents.replace(old, new))


def build(root, source):
    engine = root / "engine"
    shutil.copytree(source, engine, ignore=shutil.ignore_patterns(".git", "build"))
    parts = engine / "dependencies/submodules"
    piranha = parts / "piranha"
    solver = parts / "simple-2d-constraint-solver"
    generated = piranha / "generated"
    generated.mkdir()

    # Keep the Windows app out of the build and compile its core with Apple Clang.
    replace(engine / "src/synthesizer.cpp", '#include "../include/delta.h"', "#include <cstring>")
    for header in ("constants.h", "units.h"):
        replace(engine / "include" / header, "extern constexpr", "inline constexpr")
    replace(engine / "include/ring_buffer.h", "if (start + index < m_capacity)",
            "if (m_start + index < m_capacity)")
    replace(engine / "include/gas_system.h", """            double p_fuel = 0.0;
            double p_inert = 1.0;
            double p_o2 = 0.0;""", """            constexpr Mix(double fuel = 0.0, double inert = 1.0, double oxygen = 0.0)
                : p_fuel(fuel), p_inert(inert), p_o2(oxygen) {}
            double p_fuel;
            double p_inert;
            double p_o2;""")
    piston = engine / "src/piston_engine_simulator.cpp"
    replace(piston, "    assert(m_antialiasingFilters == nullptr);\n", "")
    replace(piston, "void PistonEngineSimulator::destroy() {",
            "void PistonEngineSimulator::destroy() {\n    Simulator::destroy();")
    replace(engine / "src/simulator.cpp", "void Simulator::destroy() {",
            "void Simulator::destroy() {\n    delete[] m_dynoTorqueSamples;\n    m_dynoTorqueSamples = nullptr;")
    references = engine / "scripting/include/object_reference_node.h"
    replace(references, "template <typename Type>\n        void overrideType()",
            "template <typename OverrideType>\n        void overrideType()")
    replace(references, "m_output.overrideType(LookupChannelType<Type>());",
            "m_output.overrideType(LookupChannelType<OverrideType>());")

    # Piranha only uses Boost for filesystem paths. Use the C++17 filesystem API.
    path_header = piranha / "include/path.h"
    contents = path_header.read_text()
    start, end = contents.index("// Forward Boost declaration"), contents.index("namespace piranha")
    path_header.write_text((contents[:start] + "#include <filesystem>\n\n" + contents[end:])
                           .replace("boost::filesystem", "std::filesystem"))
    path_source = piranha / "src/path.cpp"
    replace(path_source, "<boost/filesystem.hpp>", "<filesystem>")
    replace(path_source, "boost::filesystem", "std::filesystem")
    replace(path_source, "is_complete()", "is_absolute()")
    replace(piranha / "src/standard_allocator.cpp", "<malloc.h>", "<cstdlib>")

    # Apple's flex emits size_t signatures, unlike the vendored header.
    flex_include = piranha / "dependencies/libraries/flex/include"
    flex_header = flex_include / "FlexLexer.h"
    replace(flex_header, "#include <iostream>", "#include <iostream>\n#include <sys/types.h>")
    replace(flex_header, "int size )", "size_t size )")
    replace(flex_header, "int LexerInput( char* buf, int max_size )",
            "ssize_t LexerInput( char* buf, size_t max_size )")
    run(os.environ.get("BISON", "bison"), f"--defines={generated / 'parser.auto.h'}",
        "-o", generated / "parser.auto.cpp", piranha / "flex-bison/specification.y")
    run("/usr/bin/flex", "-o", generated / "scanner.auto.cpp", piranha / "flex-bison/scanner.l")

    core = (engine / "CMakeLists.txt").read_text().split("add_library(engine-sim STATIC", 1)[1].split("# Include files", 1)[0]
    engine_sources = [engine / name for name in re.findall(r"src/[a-z0-9_]+\.cpp", core)
                      if name != "src/audio_buffer.cpp"]
    sources = [*engine_sources, *(solver / "src").glob("*.cpp"), *(piranha / "src").glob("*.cpp"),
               *(engine / "scripting/src").glob("*.cpp"), *generated.glob("*.cpp"), Path(__file__).with_name("render.cpp")]
    objects = root / "objects"
    objects.mkdir()

    def compile_file(job):
        index, path = job
        obj = objects / f"{index}.o"
        run("clang++", "-O2", "-std=c++17", "-fms-extensions", "-pthread",
            "-I", parts, "-I", piranha / "include", "-I", generated, "-I", engine, "-I", flex_include,
            "-include", solver / "include/matrix.h", "-include", "cassert", "-include", "cstring",
            "-c", path, "-o", obj)
        return obj

    with ThreadPoolExecutor(max_workers=8) as pool:
        compiled = list(pool.map(compile_file, enumerate(sources)))
    run("clang++", "-pthread", *compiled, "-o", root / "engine-render")
    (engine / "assets/peak-road-gt.mr").write_text('import "engines/atg-video-2/08_ferrari_f136_v8.mr"\nmain()\n')
    with wave.open(str(engine / "assets/sound-library/smooth/smooth_39.wav"), "rb") as impulse:
        assert impulse.getframerate() == RATE and impulse.getnchannels() == 1 and impulse.getsampwidth() == 2
        (root / "exhaust.pcm").write_bytes(impulse.readframes(impulse.getnframes()))


def record(root, rpm, throttle):
    pcm = root / f"{rpm}-{throttle}.pcm"
    run(root / "engine-render", "assets/peak-road-gt.mr", root / "exhaust.pcm", str(rpm), str(throttle), pcm,
        cwd=root / "engine", timeout=120)
    signal = array("h")
    signal.frombytes(pcm.read_bytes())
    if sys.byteorder != "little":
        signal.byteswap()
    return signal


def sample(signal, index):
    i = int(index)
    return signal[i] + (signal[i + 1] - signal[i]) * (index - i)


def extract(signal, rpm, template=None):
    period = RATE * 120 / rpm
    start = RATE
    length = round(period * CYCLES)
    if len(signal) < start + length + 3 * period:
        raise ValueError(f"Insufficient recording for {rpm} RPM.")
    step = period / BINS
    averages = [
        sum(sample(signal, start + index * step + step_cycle * period) for step_cycle in range(CYCLES)) / CYCLES
        for index in range(BINS)
    ]
    shift = max(range(BINS), key=lambda offset: sum(
        averages[(index + offset) % BINS] * template[index] for index in range(BINS)
    )) if template else 0
    start += period + shift * step
    clip = []
    for i in range(length):
        point = start + i * CYCLES * period / length
        value = sample(signal, point)
        if i < period:
            weight = 0.5 - 0.5 * math.cos(math.pi * i / period)
            value = sample(signal, point + CYCLES * period) * (1 - weight) + value * weight
        clip.append(value)
    return clip, averages


def write_recordings(root, output):
    jobs = [(rpm, throttle) for rpm in RPM for throttle in (0.0, 0.9)]
    with ThreadPoolExecutor(max_workers=3) as pool:
        recordings = dict(zip(jobs, pool.map(lambda job: record(root, *job), jobs)))
    _, template = extract(recordings[4250, 0.9], 4250)
    clips = {rpm: tuple(extract(recordings[rpm, throttle], rpm, template)[0] for throttle in (0.0, 0.9))
             for rpm in RPM}
    peak = max(abs(value) for pair in clips.values() for clip in pair for value in clip)
    gain = 0.75 * 32767 / peak
    output.mkdir(parents=True, exist_ok=True)
    for rpm, (coast, power) in clips.items():
        data = array("h", (round(gain * value) for pair in zip(coast, power) for value in pair))
        if sys.byteorder != "little":
            data.byteswap()
        with wave.open(str(output / f"v8_{rpm}.wav"), "wb") as wav:
            wav.setparams((2, 2, RATE, 0, "NONE", "not compressed"))
            wav.writeframes(data.tobytes())


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit("Usage: generate.py <pinned Engine Sim checkout> <output directory>")
    source, destination = (Path(arg).resolve() for arg in sys.argv[1:])
    revision = run("git", "-C", source, "rev-parse", "HEAD", text=True, stdout=subprocess.PIPE).stdout.strip()
    if revision != UPSTREAM:
        sys.exit(f"Expected Engine Sim commit {UPSTREAM}.")
    with TemporaryDirectory(prefix="peak-engine-sim-") as work:
        build(Path(work), source)
        write_recordings(Path(work), destination)
