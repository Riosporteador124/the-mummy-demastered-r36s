"""Convert the Windows graphics using the layouts of the 5.5.3p4 player."""

import argparse
from pathlib import Path
import struct
import sys

from pmunity import unity_version
from pmunity.job import Job
from pmunity.shaders import blob, dxbc, step


SERIALIZER = 201608170


def install_legacy_layout():
    original_parse = dxbc.Bindings.parse
    original_line = dxbc.unity_line
    original_gl_rest = dxbc.gl_rest
    blob.SERIALIZERS[SERIALIZER] = blob.Layout('5.5.3p4', 4, 1, False)
    dxbc.SERIALIZERS = (*dxbc.SERIALIZERS, SERIALIZER)
    dxbc.unity_line = lambda version: (5, 5) if version == SERIALIZER else original_line(version)
    dxbc.gl_rest = lambda source_map: original_gl_rest(source_map)[:28]

    def parse(cls, data, serializer=None, typed=False):
        if serializer != SERIALIZER:
            return original_parse(data, serializer, typed)
        reader = dxbc._Reader(data)
        try:
            source_map = reader.i32()
            channels = [(reader.i32(), reader.i32()) for _ in range(reader.count(64))]
            buffers = []
            for _ in range(reader.count(256)):
                name, size = reader.string(), reader.i32()
                buffers.append(dxbc.ConstantBuffer(name, size, dxbc._params(reader)))
            bindings = []
            for _ in range(reader.count(256)):
                name, kind, index = reader.string(), reader.i32(), reader.i32()
                if kind == dxbc.Binding.KIND_TEXTURE:
                    packed = reader.i32()
                    extra = [packed & 255, packed >> 8]
                elif kind in (dxbc.Binding.KIND_CBUFFER, dxbc.Binding.KIND_SAMPLER):
                    extra = [reader.i32()]
                else:
                    raise dxbc.Unsupported(f'unsupported Unity 5.5 binding kind {kind}')
                bindings.append(dxbc.Binding(name, kind, index, extra))
            if reader.p != len(data):
                raise dxbc.Unsupported('trailing bytes in Unity 5.5 bindings')
            return dxbc.Bindings(source_map, channels, buffers, bindings)
        except (struct.error, ValueError, UnicodeDecodeError) as error:
            raise dxbc.Unsupported(f'invalid Unity 5.5 binding layout: {error}') from error

    dxbc.Bindings.parse = classmethod(parse)


