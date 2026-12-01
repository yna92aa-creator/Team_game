# 라디오·교수 사건 채점 서버

Node.js 22.18 이상에서 서버 환경의 `GEMINI_API_KEY` 또는 `GOOGLE_API_KEY`를 사용한다. 필요하면 `GEMINI_MODEL`로 모델을 지정할 수 있다. 기본 모델은 `gemini-3.5-flash-lite`다. [Gemini 모델 문서](https://aistudio.google.com/docs/models)

```powershell
node backend/grade-radio.mjs
```

독립 실행 시 Unity에 설정된 기본 주소 `http://127.0.0.1:8767/grade`를 사용한다. 별도 채점 서버가 이 주소를 사용 중이면 그 서버의 `/grade` 핸들러에서 `mode: "quiz"` 요청을 `caseId`로 분기한다. `rainy_night_radio_01`은 `gradeRadioQuiz`에, `professor_murder_03`은 `gradeProfessorQuiz`에 연결하고 오류의 `status`를 HTTP 상태 코드로 반환한다.

Unity Player Settings에서 HTTP를 개발 환경에 허용한다. 릴리스 빌드에서는 채점 서버를 HTTPS로 제공하고 `DeductionManager`의 `endpoint`를 해당 주소로 설정한다. [Unity HTTP 연결 설정](https://docs.unity3d.com/ja/current/ScriptReference/InsecureHttpOption.DevelopmentOnly.html)

고정 응답으로 확인하려면 `node --test backend/grade-radio.test.mjs`를 실행한다. 서버 키가 설정된 환경에서 `$env:LIVE_GEMINI = '1'`을 지정하면 4·5번의 실제 Gemini 채점도 확인한다.

## Steam 배포용 퀴즈 채점 서버

배포 컨테이너는 `LOG_GRADING_REASONS=1`을 기본값으로 사용한다. 제작자는 Render 로그에서 `grading_reasons`를 찾을 수 있다. 끄려면 Render 환경 변수에서 `LOG_GRADING_REASONS=0`으로 덮어쓴다. 교수 사건 로그에는 Gemini 판정, 키워드 조건 충족 여부, 최종 판정을 함께 기록한다. Unity에 반환하는 응답은 기존 판정 형식을 유지한다. 라디오 사건에서 Unity가 자체 채점한 문항은 Gemini 로그에 나타나지 않는다.

컨테이너의 빌드 컨텍스트는 `backend` 폴더다. 저장소 루트에서 `docker build -t detective-grading backend`로 빌드할 수 있다. 컨테이너를 호스팅 서비스에 배포하고 서버 환경 변수에 `GEMINI_API_KEY`를 등록한다. 필요하면 `GEMINI_MODEL`을 지정한다.

컨테이너는 기본적으로 8767번 포트를 사용하고, 호스팅 서비스가 `PORT`를 지정하면 해당 포트를 사용한다. 호스팅 서비스의 HTTPS 주소에서 `GET /health`가 200을 반환하는지 확인한다. Unity에서 각 퀴즈 씬의 `DeductionManager.quizEndpoint`를 해당 주소의 `/grade`로 설정한다. 런타임에 생성되는 매니저에도 적용되도록 `DeductionManager.cs`의 `quizEndpoint` 기본값을 같은 주소로 설정한 뒤 Steam용 빌드를 만든다.
