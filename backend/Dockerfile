FROM node:24-bookworm-slim
WORKDIR /app
COPY --chown=node:node grade-radio.mjs ./
ENV HOST=0.0.0.0 PORT=8767 LOG_GRADING_REASONS=1
EXPOSE 8767
USER node
CMD ["node", "grade-radio.mjs"]
