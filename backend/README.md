# 라디오 사건 채점 서버

Node.js 22.18 이상에서 서버 환경의 `GEMINI_API_KEY` 또는 `GOOGLE_API_KEY`를 사용한다. 필요하면 `GEMINI_MODEL`로 모델을 지정할 수 있다. 기본 모델은 `gemini-3.5-flash-lite`다. [Gemini 모델 문서](https://aistudio.google.com/docs/models)

```powershell
node backend/grade-radio.mjs
```

독립 실행 시 Unity에 설정된 기본 주소 `http://127.0.0.1:8765/grade`를 사용한다. 별도 채점 서버가 이 주소를 사용 중이면 그 서버의 `/grade` 핸들러에 `gradeRadioQuiz`를 연결한다. `caseId`가 `rainy_night_radio_01`이고 `mode`가 `quiz`인 요청에 적용하며, 오류의 `status`를 HTTP 상태 코드로 반환한다.

Unity Player Settings에서 HTTP를 개발 환경에 허용한다. 릴리스 빌드에서는 채점 서버를 HTTPS로 제공하고 `DeductionManager`의 `endpoint`를 해당 주소로 설정한다. [Unity HTTP 연결 설정](https://docs.unity3d.com/ja/current/ScriptReference/InsecureHttpOption.DevelopmentOnly.html)

고정 응답으로 확인하려면 `node --test backend/grade-radio.test.mjs`를 실행한다. 서버 키가 설정된 환경에서 `$env:LIVE_GEMINI = '1'`을 지정하면 4·5번의 실제 Gemini 채점도 확인한다.
