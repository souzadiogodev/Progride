"""Posição da pele em cada pose, para encostar o corpo no equipamento por medida."""
import numpy as np


class Pele:
    def __init__(self, malha, pose):
        self.pose = pose
        nomes = {g.index: g.name for g in malha.vertex_groups}
        indice = {nome: i for i, nome in enumerate(pose.repouso)}
        self.repouso = np.array([v.co[:] for v in malha.data.vertices])
        self.pesos = np.zeros((len(self.repouso), len(indice)))
        for v in malha.data.vertices:
            for g in v.groups:
                self.pesos[v.index, indice[nomes[g.group]]] = g.weight
        self.pesos /= np.maximum(self.pesos.sum(1, keepdims=True), 1e-9)
        self.inversas = np.array([m.inverted() for m in pose.repouso.values()])

    def posicoes(self):
        matrizes = np.array([self.pose.matrizes[n] for n in self.pose.repouso]) @ self.inversas
        homogeneas = np.column_stack([self.repouso, np.ones(len(self.repouso))])
        return np.einsum("vb,bij,vj->vi", self.pesos, matrizes, homogeneas, optimize=True)[:, :3]
