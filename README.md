\# On-Premise RAG Document Assistant (WIP)



> \*\*Status:\*\* 🚧 \*Work in Progress / Early Prototype\*  

> This repository contains a weekend proof-of-concept exploring a fully local, privacy-first Retrieval-Augmented Generation (RAG) pipeline built with .NET and Docker.



\## 🎯 Goal

The objective of this project is to build a secure document assistant capable of ingesting internal documents, indexing their content into a vector database, and answering user queries using locally hosted LLMs—ensuring \*\*zero data leakage\*\* to external cloud APIs.



\## 🏗️ Architecture \& Tech Stack

The entire stack is orchestrated via \*\*Docker Compose\*\* and consists of:



\* \*\*Backend API (`RagApi`):\*\* Custom REST API built in \*\*C# / .NET\*\* responsible for orchestrating document ingestion, chunking, embedding generation, vector search, and LLM prompting.

\* \*\*Document Parsing (`docling-serve`):\*\* GPU-accelerated document conversion service (\[Docling](https://github.com)) used to extract clean text and structure from complex documents (PDFs, DOCX, etc.).

\* \*\*Vector Database (`qdrant`):\*\* \[Qdrant](https://qdrant.tech) instance storing document embeddings for fast semantic similarity search.

\* \*\*Local Inference (`Ollama`):\*\* Host-connected \[Ollama](https://ollama.com) service running local models via API:

&#x20; \* \*\*Embeddings:\*\* `bge-m3`

&#x20; \* \*\*Chat / Generation:\*\* `qwen3.5-rag`



\## 🚀 Quick Start (Local Setup)



\### Prerequisites

\* Docker \& Docker Compose (with NVIDIA Container Toolkit for GPU acceleration in Docling)

\* \[Ollama](https://ollama.com) running locally on port `11434` with required models pulled:

&#x20; ```bash

&#x20; ollama pull bge-m3

&#x20; ollama pull qwen3.5:b4

&#x20; ```



\### Running the Stack

```bash

docker compose up -d --build

```

\* \*\*RAG API:\*\* `http://localhost:5000`

\* \*\*Docling UI / API:\*\* `http://localhost:5001`

\* \*\*Qdrant Dashboard:\*\* `http://localhost:6333/dashboard`



\## 🗺️ Roadmap \& Current Focus

\- \[x] Docker Compose infrastructure setup (Docling + GPU, Qdrant, .NET API)

\- \[x] Integration with local Ollama API (`bge-m3` \& `qwen3.5:b4`)

\- \[ ] Advanced document chunking strategies \& metadata filtering

\- \[ ] Citation tracking (linking answers back to exact source pages/sections)

\- \[ ] Evaluation pipeline to minimize hallucinations



