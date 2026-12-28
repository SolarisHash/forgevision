"""Loopback-only OPC UA conveyor. No physical I/O."""
import asyncio
import time
from asyncua import Server, ua, uamethod

ENDPOINT = "opc.tcp://127.0.0.1:4840/forgevision/"


async def serve():
    server = Server()
    await server.init()
    server.set_endpoint(ENDPOINT)
    server.set_security_policy([ua.SecurityPolicyType.NoSecurity])
    server.set_identity_tokens([ua.AnonymousIdentityToken])
    ns = await server.register_namespace("urn:forgevision:simulation")
    assert ns == 2

    def node(name):
        return ua.NodeId(name, ns)

    line = await server.nodes.objects.add_object_with_id(node("Line"), ua.QualifiedName("Line", ns))
    motor = await line.add_variable_with_id(node("Motor"), ua.QualifiedName("Motor", ns), ua.Variant.from_python(False))
    sensor = await line.add_variable_with_id(node("Sensor"), ua.QualifiedName("Sensor", ns), ua.Variant.from_python(False))
    tag = await line.add_variable_with_id(node("Token"), ua.QualifiedName("Token", ns), ua.Variant.from_python(""))
    progress = await line.add_variable_with_id(node("Progress"), ua.QualifiedName("Progress", ns), ua.Variant.from_python(0.0))
    route = await line.add_variable_with_id(node("Route"), ua.QualifiedName("Route", ns), ua.Variant.from_python(""))
    lock = asyncio.Lock()
    token, last, elapsed, running = "", 0.0, 0.0, False

    interlocked = True

    @uamethod
    async def exchange(parent, state, key):
        nonlocal token, last, elapsed, running, interlocked
        async with lock:
            # Idempotent virtual bin indication, keyed by lot and part.
            base, separator, disposition = key.partition("/sort:")
            destination = ""
            if separator:
                number, _, bin_name = disposition.partition(":")
                if not number.isdigit() or bin_name not in ("Hold", "Accept", "Reject", "Review"):
                    return False
                destination = base.split("/")[0] + "/" + disposition
            now = time.monotonic()
            if running and now - last >= 2.0:
                interlocked = True
            if state in ("Idle", "Paused", "Stopped", "Completed"):
                interlocked = False
            elif state != "Running" or interlocked:
                running = False
                await motor.write_value(False)
                await sensor.write_value(False)
                return False
            if key != token or state != "Running":
                elapsed = 0.0
            elif running:
                elapsed += min(now - last, 0.5)
            token, last = key, now
            running = state == "Running"
            await route.write_value(destination)
            await tag.write_value(token)
            await progress.write_value(min(1.0, elapsed / 3.0))
            await sensor.write_value(running and elapsed >= 3.0)
            await motor.write_value(running and elapsed < 3.0)
            return True

    await line.add_method_with_id(node("Exchange"), ua.QualifiedName("Exchange", ns), exchange,
                          [ua.Argument.scalar(ua.NodeIds.String), ua.Argument.scalar(ua.NodeIds.String)], [ua.Argument.scalar(ua.NodeIds.Boolean)])
    async with server:
        print("READY", ENDPOINT, flush=True)
        while True:
            await asyncio.sleep(0.1)
            async with lock:
                if running and time.monotonic() - last >= 2.0:
                    interlocked = True
                    running = False
                    elapsed = 0.0
                    await motor.write_value(False)
                    await sensor.write_value(False)
                    await progress.write_value(0.0)


if __name__ == "__main__":
    try:
        asyncio.run(serve())
    except KeyboardInterrupt:
        pass
