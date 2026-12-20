"""Envelope check for bounded OC2GRC blocks extracted by desktop drivers."""

import hashlib


def check_resources(image):
    # Callers verify the enclosing length. Internal fields are validated by
    # ClassicGameplayResourcesCodec during the subsequent cold load.
    assert len(image) > 8 + 32
    assert image[:8] in {f"OC2GRC{i:02d}".encode("ascii") for i in range(1, 12)}
    assert hashlib.sha256(image[:-32]).digest() == image[-32:]
