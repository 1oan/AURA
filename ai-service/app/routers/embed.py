"""Turns a short text (a user's Spotify taste, built C#-side from top genres and
artists) into a 384-dim embedding using the loaded sentence-transformer. The C#
app stores the result on StudentEmbedding and the scorer later compares them."""

import asyncio

from fastapi import APIRouter, Request
from pydantic import BaseModel

router = APIRouter(prefix="/embed", tags=["embed"])


class EmbedRequest(BaseModel):
    text: str


class EmbedResponse(BaseModel):
    embedding: list[float]


@router.post("", response_model=EmbedResponse)
async def embed(req: EmbedRequest, request: Request):
    model = request.app.state.model
    # encode() is CPU-bound; keep it off the event loop.
    loop = asyncio.get_running_loop()
    vector = await loop.run_in_executor(None, model.encode, req.text)
    return EmbedResponse(embedding=[float(x) for x in vector])
