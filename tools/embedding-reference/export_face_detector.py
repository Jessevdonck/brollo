import hashlib
import struct
import urllib.request
from pathlib import Path

import numpy as np
import onnx
from onnx import TensorProto, helper, numpy_helper

URL = "https://storage.googleapis.com/mediapipe-assets/face_detection_full_range.tflite"
SHA256 = "3698b18f063835bc609069ef052228fbe86d9c9a6dc8dcb7c7c2d69aed2b181b"

ROOT = Path(__file__).resolve().parents[2]
TARGET = ROOT / "models" / "faces" / "face-detector-full-range.onnx"

ADD, CONV, DEPTHWISE_CONV, DEQUANTIZE, MAX_POOL, RELU, RESHAPE, RESIZE, PAD = 0, 3, 4, 6, 17, 19, 22, 23, 34
TYPES = {0: "<f4", 1: "<f2", 2: "<i4"}


# A TensorFlow Lite file is a FlatBuffer: tables that point to their fields. The numbers of the fields come from
# https://github.com/tensorflow/tensorflow/blob/master/tensorflow/compiler/mlir/lite/schema/schema.fbs
class Table:
    def __init__(self, data: bytes, position: int):
        self.data, self.position = data, position
        self.fields = position - self.read("i", position)

    def read(self, kind: str, position: int):
        return struct.unpack_from("<" + kind, self.data, position)[0]

    def offset(self, field: int) -> int:
        entry = 4 + 2 * field
        return self.read("H", self.fields + entry) if entry < self.read("H", self.fields) else 0

    def number(self, field: int, kind: str, default=0):
        offset = self.offset(field)
        return self.read(kind, self.position + offset) if offset else default

    def target(self, field: int) -> int | None:
        offset = self.offset(field)
        return self.position + offset + self.read("I", self.position + offset) if offset else None

    def table(self, field: int) -> "Table | None":
        target = self.target(field)
        return None if target is None else Table(self.data, target)

    def tables(self, field: int) -> list["Table"]:
        start = self.target(field)
        entries = [] if start is None else [start + 4 + 4 * i for i in range(self.read("I", start))]
        return [Table(self.data, entry + self.read("I", entry)) for entry in entries]

    def array(self, field: int, dtype) -> np.ndarray:
        start = self.target(field)
        return np.array([], dtype) if start is None else np.frombuffer(
            self.data, dtype, self.read("I", start), start + 4)


class Converter:
    def __init__(self, data: bytes):
        model = Table(data, struct.unpack_from("<I", data)[0])
        self.codes = [max(code.number(0, "b"), code.number(3, "i")) for code in model.tables(1)]
        self.graph = model.tables(2)[0]
        buffers = model.tables(4)
        self.shapes, self.constants = [], {}
        for i, tensor in enumerate(self.graph.tables(0)):
            shape = tensor.array(0, "<i4").tolist()
            self.shapes.append(shape)
            values = buffers[tensor.number(2, "I")].array(0, np.uint8)
            if len(values):
                self.constants[i] = np.frombuffer(values.tobytes(), TYPES[tensor.number(1, "b")]).reshape(shape)
        self.nodes, self.weights, self.names = [], [], {}

    def add(self, kind: str, inputs: list[str], **attributes) -> str:
        output = f"t{len(self.nodes)}"
        self.nodes.append(helper.make_node(kind, inputs, [output], **attributes))
        return output

    def weight(self, values: np.ndarray) -> str:
        name = f"w{len(self.weights)}"
        self.weights.append(numpy_helper.from_array(np.ascontiguousarray(values), name))
        return name

    def convert(self) -> onnx.ModelProto:
        [image], [regions, scores] = (self.graph.array(field, "<i4").tolist() for field in (1, 2))
        # TensorFlow puts the channels last, and ONNX puts them first.
        self.names[image] = self.add("Transpose", ["image"], perm=[0, 3, 1, 2])
        for operator in self.graph.tables(3):
            inputs, [output] = operator.array(1, "<i4").tolist(), operator.array(2, "<i4").tolist()
            code = self.codes[operator.number(0, "I")]
            if code == DEQUANTIZE:
                self.constants[output] = self.constants[inputs[0]].astype(np.float32)
            else:
                self.names[output] = self.convert_operator(code, inputs, output, operator.table(4))
        self.nodes.append(helper.make_node("Identity", [self.names[regions]], ["regions"]))
        self.nodes.append(helper.make_node("Sigmoid", [self.names[scores]], ["scores"]))

        def describe(name, tensor):
            return helper.make_tensor_value_info(name, TensorProto.FLOAT, self.shapes[tensor])

        graph = helper.make_graph(
            self.nodes, "face-detector", [describe("image", image)],
            [describe("regions", regions), describe("scores", scores)], self.weights)
        model = helper.make_model(graph, opset_imports=[helper.make_opsetid("", 17)], ir_version=9)
        onnx.checker.check_model(model, full_check=True)
        return model

    def convert_operator(self, code: int, inputs: list[int], output: int, options: Table | None) -> str:
        source, shape = self.names[inputs[0]], self.shapes[inputs[0]]
        if code in (CONV, DEPTHWISE_CONV):
            depthwise = code == DEPTHWISE_CONV
            kernel = self.constants[inputs[1]].transpose((3, 0, 1, 2) if depthwise else (0, 3, 1, 2))
            strides = [options.number(2, "i"), options.number(1, "i")]
            result = self.add(
                "Conv",
                [source, self.weight(kernel), self.weight(self.constants[inputs[2]])],
                strides=strides,
                pads=self.padding(options, shape, kernel.shape[2:], strides),
                group=kernel.shape[0] if depthwise else 1)
            return self.activate(result, options.number(4 if depthwise else 3, "b"))
        if code == MAX_POOL:
            strides, size = [options.number(2, "i"), options.number(1, "i")], [options.number(4, "i"), options.number(3, "i")]
            return self.add(
                "MaxPool", [source], kernel_shape=size, strides=strides,
                pads=self.padding(options, shape, size, strides))
        if code == ADD:
            result = self.add("Add", [source, self.names[inputs[1]]])
            return self.activate(result, options.number(0, "b") if options else 0)
        if code == RELU:
            return self.add("Relu", [source])
        if code == PAD:
            sides = self.constants[inputs[1]][[0, 3, 1, 2]].T.reshape(-1).astype(np.int64)
            return self.add("Pad", [source, self.weight(sides)])
        if code == RESIZE:
            assert options.number(3, "?") and not options.number(2, "?")
            size = np.array([1, shape[3], *self.constants[inputs[1]]], np.int64)
            return self.add("Resize", [source, "", "", self.weight(size)], mode="linear")
        if code == RESHAPE:
            last = self.add("Transpose", [source], perm=[0, 2, 3, 1])
            return self.add("Reshape", [last, self.weight(np.array(self.shapes[output], np.int64))])
        raise NotImplementedError(f"operator {code}")

    def activate(self, source: str, activation: int) -> str:
        if activation == 0:
            return source
        assert activation == 1
        return self.add("Relu", [source])

    # "Same" padding gives an output of the input size divided by the stride, with the extra pixel at the end.
    def padding(self, options: Table, shape: list[int], size, strides: list[int]) -> list[int]:
        if options.number(0, "b") != 0:
            return [0, 0, 0, 0]
        totals = [
            max((-(-length // stride) - 1) * stride + kernel - length, 0)
            for length, kernel, stride in zip(shape[1:3], size, strides)
        ]
        return [total // 2 for total in totals] + [total - total // 2 for total in totals]


def main() -> None:
    with urllib.request.urlopen(URL) as response:
        data = response.read()
    if hashlib.sha256(data).hexdigest() != SHA256:
        raise SystemExit("The downloaded model is not the expected version.")
    TARGET.parent.mkdir(parents=True, exist_ok=True)
    onnx.save(Converter(data).convert(), TARGET)
    print(f"{TARGET.name}: {TARGET.stat().st_size / 1e6:.1f} MB")


if __name__ == "__main__":
    main()
