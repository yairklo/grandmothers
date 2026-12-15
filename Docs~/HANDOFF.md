# Granny Crossing: מסמך העברה לסוכן ממשיך

עודכן: 15.12.2026. קרא הכול לפני שאתה נוגע בקוד. המסמך מספיק כדי להמשיך בלי השיחה המקורית.

## התפקיד
אתה מנהל הפרויקט: מתכנן, מחלק עבודה, בודק ומחזיק את התמונה הכללית. משחק Unity 2021.3.12f1 שנבנה ל-WebGL ורץ בדפדפן ובטלפון. סבתות חוצות כביש וזורקות חפצים אחת על השנייה. ענה לבעלים בעברית, קצר וברור, ואחרי כל שלב שלח לו קישורים ומה לבדוק.

## כללי הבעלים
- ענף העבודה: `astra/online-multiplayer-v2`. כל משימה בענף `claude/...` (או קידומת משלך) עם PR אליו.
- מותר למזג לענף העבודה כשהבדיקות ירוקות ואחרי סקירה. **אין אישור למזג ל-`main`**: PR #3 פתוח, ושואלים לפני.
- C# חייב להתקמפל מול UnityEngine.Modules 2021.3. לוגיקה שלא תלויה ב-Unity מקבלת בדיקות ב-`Tools~`.
- שינויים בסצנה וב-prefabs רק במינימום, עם תיאור מדויק ב-PR. לכל קובץ תחת `Assets` צריך `.meta`.
- **Classic חייב להישאר בדיוק כמו שהוא.**
- לא לטעון שמשהו נבדק אם לא נבדק.

## מצב
עובד ונמצא בענף העבודה וב-https://yairklo.github.io/grandmothers/next/ :
- תפריט אחד לכל המצבים: מקומי, בוט, אונליין, קבוצות (PRs #6, #9).
- Classic או Extended במקומי ונגד הבוט (PR #8). Extended מוסיף כוחות, יום ולילה ותנועה מתגברת.
- קומפילציה ובדיקות אוטומטיות בכל PR (#7, #10), ובילד ב-GitHub Actions (#11, #12).

בעבודה עכשיו (שלב 3), ראה `Docs~/status/` בכל ענף:
- `claude/extended-online`: Extended באונליין ובקבוצות. ה-host קובע את החוקים והאורחים רואים אותו מצב.
- `claude/night-design`: עיצוב לילה ופנסים חדש. הבעלים ביקש **עיצוב ברמה גבוהה**, לא תיקון קטן. המשחק ביום מלא נשאר כמו שהוא, וכל מכונית חייבת להיות קריאה בלילה.

הממשק בין שניהם: כל המראה של יום ולילה הוא פונקציה של מספר אחד, `DayNightCycle.Position`. ה-host שולח אותו, והאורח קורא ל-`DayNightCycle.Show(position)`. פירוט ב-`Docs~/contract-phase3.md`.

## החלטות שכבר התקבלו
- ברירת המחדל בתפריט: Classic.
- קללה בקבוצות פוגעת ביריב הקרוב, אף פעם לא בחברה לקבוצה.
- `/online/` ו-`/teams/` יפנו בעתיד לדף הראשי. התפריט כבר תומך ב-`?mode=online`, `?mode=teams`, `?join=CODE`.
- מתוך הדוח אושרו רק הפנסים והלילה. **לא לשנות** את זמני פתיחת הכוחות, קצב התנועה, האיזון והמגן: הבעלים ציין שמשחקים יכולים להיות ארוכים מאוד, בניגוד להנחה בדוח.
- PRs #1 ו-#2 נסגרו בכוונה.

## מה הלאה
1. לסיים את שני הענפים שלמעלה, לסקור, למזג, לבנות ל-`next` ולשחק בבילד.
2. לבדוק עם הבעלים על מכשירים אמיתיים: אונליין בשני מכשירים, קבוצות בשלושה לפחות, צליל וביצועים בלילה.
3. דמויות: `Docs~/characters/README.md`. לפני הביצוע צריך תשובה לשתי השאלות שם.
4. שאר הדוח: `Docs~/expansion-review/README.md`. כל משימה דורשת אישור של הבעלים.
5. להקטין את ההורדה: 9MB עכשיו, לעומת 6MB ב-`/teams/`. שם הוקטנו תמונות המסכים (crunch), הקוד נבנה לגודל והוסרו הדוגמאות של TextMesh Pro.
6. להעביר את הדף האחד לשורש האתר ולהפנות אליו את הכתובות הישנות. רק באישור.

## איך בונים ובודקים
- אין צורך ב-Unity מותקן. ב-GitHub: Actions, "Build & Deploy WebGL", Run workflow, לבחור ענף ויעד. כ-10 דקות.
  - `next`: מפרסם ל-`/next/` באתר. רק מענף העבודה.
  - `preview`: שם את הבילד בענף `webgl-previews`, בתיקייה בשם הענף, בלי לגעת באתר.
  - בילד אחד בכל פעם. בקשה שלישית מבטלת את הממתינה.
  - הרישיון בסודות `UNITY_LICENSE` (התוכן של `Unity_lic.ulf`), `UNITY_EMAIL`, `UNITY_PASSWORD`. לא להדפיס אותם.
- שורת פקודה: `gh workflow run build-webgl.yml --ref <ענף> -f folder=preview`.
- לשחק בבילד בלי מסך: `python3 Docs~/tools/serve.py <תיקיית הבילד>`, ואז `Docs~/tools/play_build.py` (Playwright). לעדכן בו את הכתובת, ולהסתכל על הצילומים.
- בדיקות: `node --test Tests/GrannyPeer.test.cjs`, `node Tests/GrannyMobile.cjs`, `dotnet run --project Tools~/OnlineTests`, וכן `BotTests` ו-`LogicTests`, ו-`dotnet build Tools~/CompileCheck -p:GameDefines=UNITY_WEBGL`.

## מבנה הקוד
- `Assets/Scripts`: `GameController`, `Grandmother`, `Car`, `BombManager`, `GameRules` (הפקודות מהדף, הסיומת `+x` פירושה Extended).
- `Assets/Scripts/Chaos`: ההרחבה. `ChaosDirector` נוצר רק ב-Extended, דרך `GameController.SetRules`.
- `Assets/Scripts/Bot`: הבוט, דרך `IGrannyInput`.
- `Assets/Online`: אונליין (PeerJS). ה-host מריץ הכול, האורחים רק מציירים `WorldSnapshot`.
- `Assets/WebGLTemplates/GrannyOnline`: הדף והתפריט. `Assets/Plugins/WebGL/*.jslib`: הגשר לדפדפן.

## מלכודות שכבר נמצאו
- Leave טוען את הסצנה מחדש. מצב סטטי, `Time.timeScale` ו-`RuntimeInitializeOnLoadMethod` לא מתאפסים לבד.
- `GameController.Cars` הוא תמיד 10 מכוניות. `Traffic` כולל גם את הנוספות.
- החץ של הסבתא הוא `GetChild(0)`. תוספות ויזואליות באות אחריו.
- עם תנועה בשיא מהשנייה הראשונה הבוט נתקע: רוב סיבובי Easy ו-Medium לא הסתיימו תוך 10 דקות.
- הבוט לא רודף אחרי פריטים, רק אוסף במקרה.
- `#if UNITY_EDITOR` לא נבדק בקומפילציה האוטומטית.
