-- Reviewed food and medication reference data. Rule severity describes the response to a matched food label.
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
BEGIN TRANSACTION;

DECLARE @med TABLE (Ingredient nvarchar(100) PRIMARY KEY, ChineseName nvarchar(100), Category nvarchar(100), Keywords nvarchar(400));
INSERT @med VALUES
    (N'Nifedipine', N'硝苯地平', N'降血壓｜鈣離子阻斷劑', N'硝苯地平 尼菲迪平 Adalat Procardia 冠達悅'),
    (N'Felodipine', N'非洛地平', N'降血壓｜鈣離子阻斷劑', N'非洛地平 Plendil'),
    (N'Amlodipine', N'胺氯地平', N'降血壓｜鈣離子阻斷劑', N'胺氯地平 Norvasc 脈優'),
    (N'Diltiazem', N'地爾硫卓', N'降血壓｜鈣離子阻斷劑', N'地爾硫卓 Cardizem'),
    (N'Verapamil', N'維拉帕米', N'降血壓｜鈣離子阻斷劑', N'維拉帕米 Isoptin'),
    (N'Lercanidipine', N'樂卡地平', N'降血壓｜鈣離子阻斷劑', N'樂卡地平 Zanidip'),
    (N'Lisinopril', N'利辛普利', N'降血壓｜ACE 抑制劑', N'利辛普利 Zestril'),
    (N'Enalapril', N'依那普利', N'降血壓｜ACE 抑制劑', N'依那普利 Renitec'),
    (N'Captopril', N'卡托普利', N'降血壓｜ACE 抑制劑', N'卡托普利 Capoten'),
    (N'Ramipril', N'雷米普利', N'降血壓｜ACE 抑制劑', N'雷米普利 Tritace'),
    (N'Losartan', N'氯沙坦', N'降血壓｜ARB', N'氯沙坦 Cozaar'),
    (N'Valsartan', N'纈沙坦', N'降血壓｜ARB', N'纈沙坦 Diovan'),
    (N'Telmisartan', N'替米沙坦', N'降血壓｜ARB', N'替米沙坦 Micardis'),
    (N'Irbesartan', N'厄貝沙坦', N'降血壓｜ARB', N'厄貝沙坦 Aprovel'),
    (N'Candesartan', N'坎地沙坦', N'降血壓｜ARB', N'坎地沙坦 Atacand'),
    (N'Olmesartan', N'奧美沙坦', N'降血壓｜ARB', N'奧美沙坦 Olmetec'),
    (N'Bisoprolol', N'比索洛爾', N'降血壓｜β 阻斷劑', N'比索洛爾 Concor'),
    (N'Metoprolol', N'美托洛爾', N'降血壓｜β 阻斷劑', N'美托洛爾 Betaloc'),
    (N'Atenolol', N'阿替洛爾', N'降血壓｜β 阻斷劑', N'阿替洛爾 Tenormin'),
    (N'Propranolol', N'普萘洛爾', N'降血壓｜β 阻斷劑', N'普萘洛爾 Inderal'),
    (N'Carvedilol', N'卡維地洛', N'降血壓｜β 阻斷劑', N'卡維地洛 Coreg'),
    (N'Spironolactone', N'螺內酯', N'利尿劑｜心臟與血壓', N'螺內酯 Aldactone'),
    (N'Eplerenone', N'依普利酮', N'利尿劑｜心臟與血壓', N'依普利酮 Inspra'),
    (N'Furosemide', N'呋塞米', N'利尿劑｜心臟與血壓', N'呋塞米 Lasix'),
    (N'Hydrochlorothiazide', N'氫氯噻嗪', N'利尿劑｜心臟與血壓', N'氫氯噻嗪'),
    (N'Indapamide', N'吲達帕胺', N'利尿劑｜心臟與血壓', N'吲達帕胺 Natrilix'),
    (N'Simvastatin', N'辛伐他汀', N'降血脂｜Statin', N'辛伐他汀 Zocor'),
    (N'Atorvastatin', N'阿托伐他汀', N'降血脂｜Statin', N'阿托伐他汀 Lipitor 立普妥'),
    (N'Rosuvastatin', N'瑞舒伐他汀', N'降血脂｜Statin', N'瑞舒伐他汀 Crestor 冠脂妥'),
    (N'Pravastatin', N'普伐他汀', N'降血脂｜Statin', N'普伐他汀 Pravachol'),
    (N'Lovastatin', N'洛伐他汀', N'降血脂｜Statin', N'洛伐他汀 Mevacor'),
    (N'Pitavastatin', N'匹伐他汀', N'降血脂｜Statin', N'匹伐他汀 Livalo'),
    (N'Metformin', N'二甲雙胍', N'糖尿病用藥', N'二甲雙胍 Glucophage'),
    (N'Gliclazide', N'格列齊特', N'糖尿病用藥', N'格列齊特 Diamicron'),
    (N'Glimepiride', N'格列美脲', N'糖尿病用藥', N'格列美脲 Amaryl'),
    (N'Sitagliptin', N'西格列汀', N'糖尿病用藥', N'西格列汀 Januvia'),
    (N'Linagliptin', N'利格列汀', N'糖尿病用藥', N'利格列汀 Trajenta'),
    (N'Empagliflozin', N'恩格列淨', N'糖尿病用藥', N'恩格列淨 Jardiance'),
    (N'Dapagliflozin', N'達格列淨', N'糖尿病用藥', N'達格列淨 Forxiga'),
    (N'Semaglutide', N'司美格魯肽', N'糖尿病用藥', N'司美格魯肽 Ozempic Rybelsus Wegovy'),
    (N'Warfarin', N'華法林', N'抗凝血／抗血小板', N'華法林 Coumadin Marevan'),
    (N'Apixaban', N'阿哌沙班', N'抗凝血／抗血小板', N'阿哌沙班 Eliquis'),
    (N'Rivaroxaban', N'利伐沙班', N'抗凝血／抗血小板', N'利伐沙班 Xarelto'),
    (N'Dabigatran', N'達比加群', N'抗凝血／抗血小板', N'達比加群 Pradaxa'),
    (N'Clopidogrel', N'氯吡格雷', N'抗凝血／抗血小板', N'氯吡格雷 Plavix'),
    (N'Amiodarone', N'胺碘酮', N'抗心律不整', N'胺碘酮 Cordarone Pacerone'),
    (N'Flecainide', N'氟卡尼', N'抗心律不整', N'氟卡尼 Tambocor'),
    (N'Tacrolimus', N'他克莫司', N'免疫抑制', N'他克莫司 Prograf Advagraf'),
    (N'Cyclosporine', N'環孢靈', N'免疫抑制', N'環孢靈 環孢素 Neoral 新體睦'),
    (N'Mycophenolate mofetil', N'黴酚酸酯', N'免疫抑制', N'黴酚酸酯 山喜多 CellCept'),
    (N'Metronidazole', N'甲硝唑', N'抗細菌／抗原蟲', N'甲硝唑 Flagyl'),
    (N'Tinidazole', N'替硝唑', N'抗細菌／抗原蟲', N'替硝唑 Tindamax'),
    (N'Linezolid', N'利奈唑胺', N'抗細菌／抗原蟲', N'利奈唑胺 Zyvox'),
    (N'Ciprofloxacin', N'環丙沙星', N'抗細菌／抗原蟲', N'環丙沙星 Cipro Ciproxin'),
    (N'Amoxicillin', N'阿莫西林', N'抗細菌／抗原蟲', N'阿莫西林'),
    (N'Doxycycline', N'多西環素', N'抗細菌／抗原蟲', N'多西環素 Vibramycin'),
    (N'Fexofenadine', N'非索非那定', N'過敏用藥', N'非索非那定 Allegra'),
    (N'Cetirizine', N'西替利嗪', N'過敏用藥', N'西替利嗪 Zyrtec'),
    (N'Loratadine', N'氯雷他定', N'過敏用藥', N'氯雷他定 Claritin'),
    (N'Buspirone', N'丁螺環酮', N'精神科用藥', N'丁螺環酮 BuSpar'),
    (N'Phenelzine', N'苯乙肼', N'精神科用藥', N'苯乙肼 Nardil'),
    (N'Sertraline', N'舍曲林', N'精神科用藥', N'舍曲林 Zoloft'),
    (N'Fluoxetine', N'氟西汀', N'精神科用藥', N'氟西汀 Prozac'),
    (N'Escitalopram', N'艾司西酞普蘭', N'精神科用藥', N'艾司西酞普蘭 Lexapro'),
    (N'Levothyroxine', N'左旋甲狀腺素', N'甲狀腺用藥', N'左旋甲狀腺素 左甲狀腺素 Synthroid Eltroxin'),
    (N'Methimazole', N'甲硫咪唑', N'甲狀腺用藥', N'甲硫咪唑 Tapazole'),
    (N'Omeprazole', N'奧美拉唑', N'其他常見用藥', N'奧美拉唑 Losec'),
    (N'Alendronate', N'阿侖膦酸', N'其他常見用藥', N'阿侖膦酸 Fosamax'),
    (N'Allopurinol', N'別嘌醇', N'其他常見用藥', N'別嘌醇 Zyloprim'),
    (N'Colchicine', N'秋水仙素', N'其他常見用藥', N'秋水仙素 Colcrys'),
    (N'Acetaminophen', N'乙醯胺酚', N'其他常見用藥', N'乙醯胺酚 對乙醯氨基酚 普拿疼 Panadol'),
    (N'Ibuprofen', N'布洛芬', N'其他常見用藥', N'布洛芬 Advil');

UPDATE t SET DISPLAY_NAME=CONCAT(s.ChineseName,N'（',s.Ingredient,N'）'),CATEGORY=s.Category,KEYWORDS=s.Keywords
FROM dbo.MEDICATION_CATALOG t JOIN @med s ON t.INGREDIENT=s.Ingredient
WHERE t.DISPLAY_NAME<>CONCAT(s.ChineseName,N'（',s.Ingredient,N'）') OR t.CATEGORY<>s.Category OR t.KEYWORDS<>s.Keywords;
INSERT dbo.MEDICATION_CATALOG (INGREDIENT,DISPLAY_NAME,CATEGORY,KEYWORDS)
SELECT Ingredient,CONCAT(ChineseName,N'（',Ingredient,N'）'),Category,Keywords FROM @med s
WHERE NOT EXISTS (SELECT 1 FROM dbo.MEDICATION_CATALOG t WHERE t.INGREDIENT=s.Ingredient);

DECLARE @food TABLE (FoodKey varchar(45) PRIMARY KEY, Label nvarchar(120), Terms nvarchar(2000));
INSERT @food VALUES
    (N'grapefruit', N'葡萄柚及葡萄柚汁', N'["葡萄柚","西柚","grapefruit","grapefruitjuice","pinkgrapefruit"]'),
    (N'grapefruitjuice', N'葡萄柚汁', N'["葡萄柚汁","葡萄柚果汁","西柚汁","grapefruit juice","grapefruitjuice"]'),
    (N'fruitjuice', N'葡萄柚、柳橙或蘋果汁', N'["葡萄柚汁","葡萄柚果汁","西柚汁","柳橙汁","柳橙果汁","橙子汁","橙汁","蘋果汁","蘋果果汁","grapefruit juice","orange juice","apple juice","grapefruitjuice","orangejuice","applejuice"]'),
    (N'pomelo', N'文旦／柚子', N'["文旦","白柚","蜜柚","柚子","pomelo"]'),
    (N'cranberry', N'蔓越莓汁', N'["蔓越莓汁","蔓越莓果汁","cranberry juice","cranberryjuice"]'),
    (N'ksalt', N'含鉀代鹽或低鈉鹽', N'["低鈉鹽","低鈉代鹽","鉀鹽","氯化鉀","含鉀代鹽","低鈉高鉀鹽","potassium chloride","potassium salt substitute","!無鉀","!不含鉀","!potassium-free"]'),
    (N'vitk', N'富含維生素 K 的深綠蔬菜', N'["菠菜","羽衣甘藍","芥藍","龍鬚菜","青花菜","綠花椰菜","甘藍葉"]'),
    (N'alcohol', N'酒精飲品及含酒配料', N'["啤酒","紅酒","白酒","葡萄酒","威士忌","米酒","清酒","燒酒","伏特加","梅酒","調酒","紹興酒","酒釀","酒精飲料","食用酒精","=酒精","beer","wine","whisky","whiskey","vodka","sake","alcoholic drink","=alcohol","!無酒精","!零酒精","!不含酒精","!去酒精","!酒精度0%","!alcohol-free","!alcohol free","!non-alcoholic","!nonalcoholic","!zero alcohol"]'),
    (N'alcohol-drinks', N'酒精飲品', N'["啤酒","紅酒","白酒","葡萄酒","威士忌","清酒","燒酒","伏特加","梅酒","調酒","紹興酒","酒精飲料","酒精飲品","beer","wine","whisky","whiskey","vodka","sake","alcoholic drink","!無酒精","!零酒精","!不含酒精","!去酒精","!酒精度0%","!alcohol-free","!alcohol free","!non-alcoholic","!nonalcoholic","!zero alcohol","!紅酒醋","!白酒醋","!葡萄酒醋","!wine vinegar","!啤酒酵母"]'),
    (N'tyramine', N'高酪胺的熟成或發酵食品', N'["熟成起司","藍紋起司","藍紋奶酪","帕瑪森","起司帕瑪森","風乾香腸","沙拉米","salami","德式酸菜","生啤酒","紅酒"]'),
    (N'coffee', N'咖啡或濃茶', N'["咖啡","美式咖啡","拿鐵","濃茶","espresso"]'),
    (N'alendronate-drinks', N'咖啡、果汁等飲品', N'["咖啡","拿鐵","果汁","柳橙汁","橙汁","橙子汁","葡萄汁","葡萄柚汁","蘋果汁","鮮奶","鮮乳","牛奶","豆漿","紅茶","綠茶","奶茶","汽水","礦泉水","coffee","latte","espresso","juice","milk","tea","mineral water"]'),
    (N'cipro-dairy-juice', N'牛奶、優格或添加鈣的果汁', N'["牛奶","鮮奶","鮮乳","優格","優酪乳","高鈣果汁","鈣強化果汁","添加鈣的果汁","添加鈣果汁","milk","yogurt","calcium-fortified juice","!豆奶","!燕麥奶","!植物性牛奶","!soy milk","!soymilk","!soya milk","!oat milk","!almond milk","!rice milk","!plant milk"]'),
    (N'levothyroxine-walnut-soy', N'核桃或含大豆粉的食品', N'["核桃","胡桃","大豆粉","黃豆粉","大豆麵粉","黃豆麵粉","walnut","walnuts","soybean flour","soy flour"]'),
    (N'milk', N'乳製品', N'["牛奶","鮮奶","鮮乳","奶粉","乳粉","乳清","奶油","起司","乳酪","奶酪","優格","優酪乳","煉乳","全脂乳","鮮奶茶","milk","cheese","yogurt","whey"]'),
    (N'lactose', N'含乳糖的乳品', N'["鮮奶","鮮乳","牛奶","奶粉","乳粉","煉乳","鮮奶茶","鮮奶拿鐵","乳糖","!無乳糖","!零乳糖","!去乳糖"]'),
    (N'egg', N'蛋及蛋製品', N'["=蛋","雞蛋","鴨蛋","鴿蛋","鵪鶉蛋","鳥蛋","煎蛋","蒸蛋","炒蛋","滷蛋","水煮蛋","茶葉蛋","溏心蛋","糖心蛋","半熟蛋","溫泉蛋","水波蛋","太陽蛋","鹹蛋","鐵蛋","蛋餅","蛋捲","蛋花","玉子燒","荷包蛋","蛋黃","蛋白液","皮蛋","美乃滋","mayonnaise","egg"]'),
    (N'shell', N'甲殼類', N'["=蝦","=蟹","蝦仁","蝦肉","蝦米","蝦皮","蝦醬","甜蝦","鮮蝦","明蝦","龍蝦","白蝦","草蝦","小龍蝦","龍蝦肉","蟹肉","螃蟹","蟹黃","蟹膏","雪蟹","帝王蟹","shrimp","crab","lobster"]'),
    (N'fish', N'魚類', N'["=魚","魚片","魚排","魚肉","魚丸","魚漿","魚露","魚柳","魚卵","鮭魚","三文魚","鯷魚","沙丁魚","鮪魚","鯖魚","鱈魚","鯛魚","鯡魚","虱目魚","鯊魚","吳郭魚","小魚乾","鱸魚","fish","salmon","tuna","anchovy"]'),
    (N'mollusk', N'螺貝及頭足類', N'["蛤蜊","蛤仔","文蛤","蚵仔","牡蠣","生蠔","鮑魚","干貝","扇貝","淡菜","貽貝","海瓜子","小卷","魷魚","花枝","章魚","墨魚","octopus","oyster","clam","squid","mussel"]'),
    (N'peanut', N'花生', N'["花生","花生醬","土豆仁","peanut"]'),
    (N'nuts', N'堅果類', N'["杏仁","核桃","腰果","開心果","榛果","夏威夷豆","胡桃","松子","巴西堅果","混合堅果","堅果粉","almond","walnut","cashew","pistachio"]'),
    (N'soy', N'大豆及大豆製品', N'["大豆","黃豆","豆漿","豆乳","豆腐","豆乾","豆皮","腐竹","豆花","味噌","醬油","毛豆","黃豆粉","豆瓣醬","soy","tofu","miso"]'),
    (N'gluten', N'含麩質穀物', N'["小麥","麥麩","麩質","大麥","黑麥","裸麥","麥芽","麵筋","麵粉","吐司","麵包","麵條","烏龍麵","拉麵","意大利麵","義大利麵","牛肉麵","蛋餅皮","麵包丁","gluten","wheat","barley","rye"]'),
    (N'sesame', N'芝麻', N'["芝麻","芝蔴","黑麻醬","白麻醬","麻油","胡麻油","胡麻醬","香油","sesame","tahini"]'),
    (N'mango', N'芒果', N'["芒果","愛文芒果","mango"]'),
    (N'kiwi', N'奇異果', N'["奇異果","獼猴桃","奇異果汁","kiwi","kiwifruit"]'),
    (N'sulfite', N'標示含亞硫酸鹽的食材', N'["亞硫酸鹽","二氧化硫","焦亞硫酸鈉","焦亞硫酸鉀","亞硫酸氫鈉","sulfites","sulphites","sulfur dioxide","sulfurdioxide"]'),
    (N'beef', N'牛肉及牛肉製品', N'["牛肉","牛排","牛絞肉","牛筋","牛腱","牛肚","牛腩","牛舌","牛小排","牛肉湯","肥牛","牛骨湯","beef"]'),
    (N'pork', N'豬肉及豬肉製品', N'["豬肉","豬排","豬絞肉","豬腳","豬五花","排骨","豬大骨湯","肉燥","滷肉飯","炸豬排","培根","火腿","豬里肌","bacon","pork","ham"]'),
    (N'poultry', N'禽肉', N'["雞肉","雞腿","雞胸","雞絲","雞翅","雞排","鴨肉","鴨腿","鴨胸","烤鴨","燒鵝","鵝肉","火雞","鴿肉","禽肉","chicken","turkey","duck"]'),
    (N'othermeat', N'其他動物肉品及肉湯', N'["羊肉","羊排","羊腿","羊大骨","牛羊骨","高湯粉","雞高湯","雞湯","鴨湯","柴魚","柴魚高湯","羊肉湯","lamb"]'),
    (N'organs', N'動物內臟', N'["豬肝","雞肝","牛肝","牛肚","豬肚","豬腸","肥腸","大腸","雞心","雞胗","腰子","肝連","鵝肝"]'),
    (N'raw', N'生食', N'["生魚片","刺身","生蠔","生牛肉","生蝦","生干貝","生蛋","生蛋黃","生拌","牛肉塔塔","sashimi"]'),
    (N'salty', N'常見高鈉食材', N'["培根","火腿","醃肉","鹹魚","醃魚","鹹蛋","酸菜","榨菜","醃蘿蔔","泡麵","調味粉","湯底","濃湯","醬油","豆瓣醬","泡菜","香腸","火鍋湯底"]'),
    (N'sweet', N'含糖飲料', N'["可樂","汽水","含糖飲料","含糖茶","全糖奶茶","珍珠奶茶","黑糖奶茶","黑糖珍珠","糖飲","運動飲料","蜂蜜水","甜豆漿","加糖豆漿","!無糖可樂","!零糖可樂","!零卡可樂","!無糖汽水"]'),
    (N'potassium', N'較高鉀食材', N'["香蕉","酪梨","椰子水","果乾","番茄汁","菠菜","烤馬鈴薯"]'),
    (N'phosphorus', N'含磷添加物或較高磷食材', N'["磷酸鹽","磷酸鈉","磷酸鉀","多磷酸鹽","可樂","加工起司"]'),
    (N'iodine', N'海藻等含碘食材', N'["海帶","昆布","紫菜","海苔","碘鹽","褐藻"]'),
    (N'fatty', N'油炸或高脂配料', N'["炸雞","炸豬排","油條","炸薯條","薯條","五花肉","豬油","奶油","奶精","炸排骨","肥牛"]'),
    (N'hard', N'質地硬脆的食物', N'["堅果類","花生","核桃","腰果","硬糖","瓜子","爆米花","生紅蘿蔔","法式長棍","脆餅"]');

DECLARE @changedFood TABLE (FoodKey varchar(45) PRIMARY KEY);
UPDATE t SET FOOD_NAME=s.Label,TERMS_JSON=s.Terms
OUTPUT inserted.FOOD_KEY INTO @changedFood
FROM dbo.FOOD_SAFETY_FOODS t JOIN @food s ON t.FOOD_KEY=s.FoodKey
WHERE t.FOOD_NAME<>s.Label OR t.TERMS_JSON<>s.Terms;
INSERT dbo.FOOD_SAFETY_FOODS (FOOD_KEY,FOOD_NAME,TERMS_JSON)
OUTPUT inserted.FOOD_KEY INTO @changedFood
SELECT FoodKey,Label,Terms FROM @food s
WHERE NOT EXISTS (SELECT 1 FROM dbo.FOOD_SAFETY_FOODS t WHERE t.FOOD_KEY=s.FoodKey);

DECLARE @rule TABLE (
    RuleId varchar(85) PRIMARY KEY, Kind varchar(14), Subject nvarchar(150), FoodKey varchar(45),
    Severity tinyint, ActionName varchar(14), Impact nvarchar(450), Advice nvarchar(350),
    SourceTitle nvarchar(200), SourceUrl nvarchar(700)
);
INSERT @rule VALUES
    (N'med-nifedipine-grapefruit', N'medication', N'Nifedipine', N'grapefruit', 3, N'avoid', N'葡萄柚會抑制腸道的 CYP3A4，可能讓 Nifedipine 的血中濃度升高，造成頭暈或血壓過低。', N'服用期間請避開葡萄柚及葡萄柚汁。錯開幾小時仍可能受到影響。', N'DailyMed｜Adalat CC（Nifedipine）仿單', N'https://dailymed.nlm.nih.gov/dailymed/fda/fdaDrugXsl.cfm?setid=8d247bfb-8309-4cb8-847c-b4619a3d36d8'),
    (N'med-felodipine-grapefruit', N'medication', N'Felodipine', N'grapefruit', 3, N'avoid', N'葡萄柚可能使 Felodipine 濃度升高，增加頭暈、潮紅或低血壓的風險。', N'服用期間請避開葡萄柚及葡萄柚汁。', N'DailyMed｜Felodipine 仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=45e3094c-7755-48c2-be65-c0377f18a400'),
    (N'med-simvastatin-grapefruit', N'medication', N'Simvastatin', N'grapefruit', 3, N'avoid', N'葡萄柚可能提高 Simvastatin 濃度，增加肌肉損傷或橫紋肌溶解的風險。', N'服用期間請避開葡萄柚及葡萄柚汁。', N'DailyMed｜Simvastatin 仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=30fe2447-4dd3-43e6-bac5-0f754ab77c3a'),
    (N'med-atorvastatin-grapefruit', N'medication', N'Atorvastatin', N'grapefruit', 2, N'limit', N'大量葡萄柚汁可能使 Atorvastatin 濃度升高，增加肌肉副作用的風險。', N'避免大量飲用葡萄柚汁，可改選白開水。', N'DailyMed｜Lipitor（Atorvastatin）仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=a60cc18b-0631-4cf0-b021-9f52224ece65'),
    (N'med-tacrolimus-grapefruit', N'medication', N'Tacrolimus', N'grapefruit', 3, N'avoid', N'葡萄柚可能提高 Tacrolimus 血中濃度，增加腎毒性與其他不良反應。', N'服用期間請避開葡萄柚及葡萄柚汁。', N'DailyMed｜Tacrolimus 仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=4b310c6b-e035-4e44-9573-4001d58b2ad5'),
    (N'med-cyclosporine-grapefruit', N'medication', N'Cyclosporine', N'grapefruit', 3, N'avoid', N'葡萄柚會提高 Cyclosporine 的血中濃度，可能增加腎臟副作用。', N'服用期間請避開葡萄柚及葡萄柚汁。', N'DailyMed｜Neoral（Cyclosporine）仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=94461af3-11f1-4670-95d4-2965b9538ae3'),
    (N'med-amiodarone-grapefruit', N'medication', N'Amiodarone', N'grapefruit', 3, N'avoid', N'葡萄柚汁可能提高 Amiodarone 的濃度，增加藥物副作用的風險。', N'服用期間請避開葡萄柚及葡萄柚汁。', N'美國 FDA｜葡萄柚與藥品交互作用', N'https://www.fda.gov/consumers/consumer-updates/grapefruit-juice-and-some-drugs-dont-mix'),
    (N'med-buspirone-grapefruit', N'medication', N'Buspirone', N'grapefruit', 2, N'limit', N'大量葡萄柚汁會升高 Buspirone 濃度，可能加重頭暈等副作用。', N'避免大量飲用葡萄柚汁，可改選白開水。', N'DailyMed｜Buspirone 仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=18e90d65-4a3a-864e-e063-6294a90ae99d'),
    (N'med-fexofenadine-fruitjuice', N'medication', N'Fexofenadine', N'fruitjuice', 2, N'timing', N'葡萄柚、柳橙或蘋果汁可能減少 Fexofenadine 吸收，讓抗過敏效果變弱。', N'請用白開水服藥，這些果汁不要和藥一起喝。', N'DailyMed｜Fexofenadine 仿單（果汁）', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=e5a207e4-472b-4bf9-8cd3-a018ef3a82bb'),
    (N'med-spironolactone-ksalt', N'medication', N'Spironolactone', N'ksalt', 3, N'avoid', N'Spironolactone 會保留鉀。含鉀代鹽可能讓血鉀過高，嚴重時會影響心律。', N'若低鈉鹽含氯化鉀，請先避開，可用香草或蔥調味。', N'DailyMed｜Spironolactone 仿單', N'https://www.dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?audience=consumer&setid=73564b3d-8ede-4008-b75c-1277153b5bb6'),
    (N'med-warfarin-vitk', N'medication', N'Warfarin', N'vitk', 1, N'maintain', N'短時間大幅改變維生素 K 攝取，可能使 Warfarin 的抗凝血效果不穩。', N'深綠蔬菜可照平常的份量吃，維持每週攝取量穩定。', N'NHS｜Warfarin 飲食注意事項', N'https://www.nhs.uk/medicines/anticoagulants/considerations/'),
    (N'med-warfarin-cranberry', N'medication', N'Warfarin', N'cranberry', 2, N'avoid', N'蔓越莓汁可能影響 Warfarin 的抗凝血控制，增加出血風險。', N'可以換成白開水。', N'NHS｜Warfarin 飲食注意事項', N'https://www.nhs.uk/medicines/anticoagulants/considerations/'),
    (N'med-warfarin-grapefruitjuice', N'medication', N'Warfarin', N'grapefruitjuice', 2, N'avoid', N'葡萄柚汁可能影響 Warfarin 的抗凝血控制。', N'服用期間請避開葡萄柚汁。', N'NHS｜Warfarin 飲食注意事項', N'https://www.nhs.uk/medicines/anticoagulants/considerations/'),
    (N'med-metronidazole-alcohol', N'medication', N'Metronidazole', N'alcohol', 2, N'avoid', N'酒精可能和 Metronidazole 併用後引起腹絞痛、噁心、嘔吐、頭痛或潮紅。', N'用藥期間及療程結束後至少三天避開酒精。', N'DailyMed｜Metronidazole 仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=dc8e448e-ac4e-4efc-8851-c368e31b9d69'),
    (N'med-tinidazole-alcohol', N'medication', N'Tinidazole', N'alcohol', 2, N'avoid', N'酒精可能和 Tinidazole 併用後引起噁心、腹絞痛、頭痛或潮紅。', N'用藥期間及療程結束後至少三天避開酒精。', N'DailyMed｜Tindamax（Tinidazole）仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=bc5aaeb2-a7c3-4ff5-a2be-4eaf162453fb'),
    (N'med-linezolid-tyramine', N'medication', N'Linezolid', N'tyramine', 2, N'limit', N'大量高酪胺食物與 Linezolid 搭配，可能使血壓明顯升高。', N'這餐避開熟成起司及風乾肉品，可改選現煮食材。', N'DailyMed｜Linezolid 仿單', N'https://www.dailymed.nlm.nih.gov/dailymed/fda/fdaDrugXsl.cfm?setid=90dd8c13-c428-4472-91e5-5b1fcdc4fce3&type=display'),
    (N'med-phenelzine-tyramine', N'medication', N'Phenelzine', N'tyramine', 3, N'avoid', N'高酪胺食物與 Phenelzine 同用，可能引發嚴重血壓升高。', N'請避開這類熟成或發酵食物。', N'DailyMed｜Nardil（Phenelzine）仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=513a41d0-37d4-4355-8a6d-a2c643bce6fa'),
    (N'med-ciprofloxacin-milk', N'medication', N'Ciprofloxacin', N'cipro-dairy-juice', 2, N'timing', N'只搭配牛奶、優格或添加鈣的果汁服用 Ciprofloxacin，可能減少藥物吸收。', N'用白開水送藥。仿單允許隨含這些食材的正餐服用。', N'美國 FDA｜Cipro（Ciprofloxacin）仿單', N'https://www.accessdata.fda.gov/drugsatfda_docs/label/2024/019537s095%2C020780s050lbl.pdf'),
    (N'med-levothyroxine-grapefruitjuice', N'medication', N'Levothyroxine', N'grapefruitjuice', 2, N'timing', N'葡萄柚汁可能延遲 Levothyroxine 吸收，使吸收量下降。', N'服藥時用白開水，服用時間依藥袋指示。', N'DailyMed｜Levothyroxine 仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=cfab474d-3272-41fd-a8ec-762dd1a84fa6'),
    (N'med-nifedipine-pomelo', N'medication', N'Nifedipine', N'pomelo', 2, N'limit', N'部分柚類可能產生與葡萄柚類似的交互作用，影響用藥濃度。', N'可換成非柚類水果，遵循藥袋上對柚類的指示。', N'臺灣食藥署｜柚類與用藥注意事項', N'https://www.fda.gov.tw/Tc/PublishOtherEpaperContent.aspx?id=1475&r=666190815&tid=4471'),
    (N'med-felodipine-pomelo', N'medication', N'Felodipine', N'pomelo', 2, N'limit', N'部分柚類可能產生與葡萄柚類似的交互作用，影響用藥濃度。', N'可換成非柚類水果，遵循藥袋上對柚類的指示。', N'臺灣食藥署｜柚類與用藥注意事項', N'https://www.fda.gov.tw/Tc/PublishOtherEpaperContent.aspx?id=1475&r=666190815&tid=4471'),
    (N'med-simvastatin-pomelo', N'medication', N'Simvastatin', N'pomelo', 2, N'limit', N'部分柚類可能產生與葡萄柚類似的交互作用，影響用藥濃度。', N'可換成非柚類水果，遵循藥袋上對柚類的指示。', N'臺灣食藥署｜柚類與用藥注意事項', N'https://www.fda.gov.tw/Tc/PublishOtherEpaperContent.aspx?id=1475&r=666190815&tid=4471'),
    (N'med-atorvastatin-pomelo', N'medication', N'Atorvastatin', N'pomelo', 2, N'limit', N'部分柚類可能產生與葡萄柚類似的交互作用，影響用藥濃度。', N'可換成非柚類水果，遵循藥袋上對柚類的指示。', N'臺灣食藥署｜柚類與用藥注意事項', N'https://www.fda.gov.tw/Tc/PublishOtherEpaperContent.aspx?id=1475&r=666190815&tid=4471'),
    (N'med-tacrolimus-pomelo', N'medication', N'Tacrolimus', N'pomelo', 2, N'limit', N'部分柚類可能產生與葡萄柚類似的交互作用，影響用藥濃度。', N'可換成非柚類水果，遵循藥袋上對柚類的指示。', N'臺灣食藥署｜柚類與用藥注意事項', N'https://www.fda.gov.tw/Tc/PublishOtherEpaperContent.aspx?id=1475&r=666190815&tid=4471'),
    (N'med-cyclosporine-pomelo', N'medication', N'Cyclosporine', N'pomelo', 2, N'limit', N'部分柚類可能產生與葡萄柚類似的交互作用，影響用藥濃度。', N'可換成非柚類水果，遵循藥袋上對柚類的指示。', N'臺灣食藥署｜柚類與用藥注意事項', N'https://www.fda.gov.tw/Tc/PublishOtherEpaperContent.aspx?id=1475&r=666190815&tid=4471'),
    (N'med-amiodarone-pomelo', N'medication', N'Amiodarone', N'pomelo', 2, N'limit', N'部分柚類可能產生與葡萄柚類似的交互作用，影響用藥濃度。', N'可換成非柚類水果，遵循藥袋上對柚類的指示。', N'臺灣食藥署｜柚類與用藥注意事項', N'https://www.fda.gov.tw/Tc/PublishOtherEpaperContent.aspx?id=1475&r=666190815&tid=4471'),
    (N'med-buspirone-pomelo', N'medication', N'Buspirone', N'pomelo', 2, N'limit', N'部分柚類可能產生與葡萄柚類似的交互作用，影響用藥濃度。', N'可換成非柚類水果，遵循藥袋上對柚類的指示。', N'臺灣食藥署｜柚類與用藥注意事項', N'https://www.fda.gov.tw/Tc/PublishOtherEpaperContent.aspx?id=1475&r=666190815&tid=4471'),
    (N'allergy-shell', N'allergy', N'甲殼類（蝦、蟹）', N'shell', 3, N'avoid', N'餐點標記含你登記的過敏原，可能引發過敏反應。', N'請勿食用含這項食材的餐點。', N'臺灣食藥署｜食品過敏原標示規定', N'https://foodlabel.fda.gov.tw/FdaFrontEndApp/Law/Edit?SystemId=4b3b672e-3055-41a8-be76-7acc198d4f5b'),
    (N'allergy-fish', N'allergy', N'魚類', N'fish', 3, N'avoid', N'餐點標記含你登記的過敏原，可能引發過敏反應。', N'請勿食用含這項食材的餐點。', N'臺灣食藥署｜食品過敏原標示規定', N'https://foodlabel.fda.gov.tw/FdaFrontEndApp/Law/Edit?SystemId=4b3b672e-3055-41a8-be76-7acc198d4f5b'),
    (N'allergy-mollusk', N'allergy', N'螺貝類', N'mollusk', 3, N'avoid', N'餐點標記含你登記的過敏原，可能引發過敏反應。', N'請勿食用含這項食材的餐點。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'allergy-egg', N'allergy', N'蛋', N'egg', 3, N'avoid', N'餐點標記含你登記的過敏原，可能引發過敏反應。', N'請勿食用含這項食材的餐點。', N'臺灣食藥署｜食品過敏原標示規定', N'https://foodlabel.fda.gov.tw/FdaFrontEndApp/Law/Edit?SystemId=4b3b672e-3055-41a8-be76-7acc198d4f5b'),
    (N'allergy-milk', N'allergy', N'牛奶與乳製品', N'milk', 3, N'avoid', N'餐點標記含你登記的過敏原，可能引發過敏反應。', N'請勿食用含這項食材的餐點。', N'臺灣食藥署｜食品過敏原標示規定', N'https://foodlabel.fda.gov.tw/FdaFrontEndApp/Law/Edit?SystemId=4b3b672e-3055-41a8-be76-7acc198d4f5b'),
    (N'allergy-peanut', N'allergy', N'花生', N'peanut', 3, N'avoid', N'餐點標記含你登記的過敏原，可能引發過敏反應。', N'請勿食用含這項食材的餐點。', N'臺灣食藥署｜食品過敏原標示規定', N'https://foodlabel.fda.gov.tw/FdaFrontEndApp/Law/Edit?SystemId=4b3b672e-3055-41a8-be76-7acc198d4f5b'),
    (N'allergy-nuts', N'allergy', N'堅果類', N'nuts', 3, N'avoid', N'餐點標記含你登記的過敏原，可能引發過敏反應。', N'請勿食用含這項食材的餐點。', N'臺灣食藥署｜食品過敏原標示規定', N'https://foodlabel.fda.gov.tw/FdaFrontEndApp/Law/Edit?SystemId=4b3b672e-3055-41a8-be76-7acc198d4f5b'),
    (N'allergy-soy', N'allergy', N'大豆', N'soy', 3, N'avoid', N'餐點標記含你登記的過敏原，可能引發過敏反應。', N'請勿食用含這項食材的餐點。', N'臺灣食藥署｜食品過敏原標示規定', N'https://foodlabel.fda.gov.tw/FdaFrontEndApp/Law/Edit?SystemId=4b3b672e-3055-41a8-be76-7acc198d4f5b'),
    (N'allergy-gluten', N'allergy', N'含麩質穀物（小麥、大麥）', N'gluten', 3, N'avoid', N'餐點標記含你登記的過敏原，可能引發過敏反應。', N'請勿食用含這項食材的餐點。', N'臺灣食藥署｜食品過敏原標示規定', N'https://foodlabel.fda.gov.tw/FdaFrontEndApp/Law/Edit?SystemId=4b3b672e-3055-41a8-be76-7acc198d4f5b'),
    (N'allergy-sesame', N'allergy', N'芝麻', N'sesame', 3, N'avoid', N'餐點標記含你登記的過敏原，可能引發過敏反應。', N'請勿食用含這項食材的餐點。', N'臺灣食藥署｜食品過敏原標示規定', N'https://foodlabel.fda.gov.tw/FdaFrontEndApp/Law/Edit?SystemId=4b3b672e-3055-41a8-be76-7acc198d4f5b'),
    (N'allergy-mango', N'allergy', N'芒果', N'mango', 3, N'avoid', N'餐點標記含你登記的過敏原，可能引發過敏反應。', N'請勿食用含這項食材的餐點。', N'臺灣食藥署｜食品過敏原標示規定', N'https://foodlabel.fda.gov.tw/FdaFrontEndApp/Law/Edit?SystemId=4b3b672e-3055-41a8-be76-7acc198d4f5b'),
    (N'allergy-kiwi', N'allergy', N'奇異果', N'kiwi', 3, N'avoid', N'餐點標記含你登記的過敏原，可能引發過敏反應。', N'請勿食用含這項食材的餐點。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'allergy-sulfite', N'allergy', N'亞硫酸鹽', N'sulfite', 3, N'avoid', N'餐點標記含你登記的過敏原，可能引發過敏反應。', N'請勿食用含這項食材的餐點。', N'臺灣食藥署｜食品過敏原標示規定', N'https://foodlabel.fda.gov.tw/FdaFrontEndApp/Law/Edit?SystemId=4b3b672e-3055-41a8-be76-7acc198d4f5b'),
    (N'diet-vegan-beef', N'restriction', N'全素（純植物性）', N'beef', 1, N'substitute', N'這項食材與你選的素食設定衝突。', N'改選符合你設定的植物性餐點。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-vegan-pork', N'restriction', N'全素（純植物性）', N'pork', 1, N'substitute', N'這項食材與你選的素食設定衝突。', N'改選符合你設定的植物性餐點。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-vegan-poultry', N'restriction', N'全素（純植物性）', N'poultry', 1, N'substitute', N'這項食材與你選的素食設定衝突。', N'改選符合你設定的植物性餐點。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-vegan-othermeat', N'restriction', N'全素（純植物性）', N'othermeat', 1, N'substitute', N'這項食材與你選的素食設定衝突。', N'改選符合你設定的植物性餐點。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-vegan-fish', N'restriction', N'全素（純植物性）', N'fish', 1, N'substitute', N'這項食材與你選的素食設定衝突。', N'改選符合你設定的植物性餐點。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-vegan-shell', N'restriction', N'全素（純植物性）', N'shell', 1, N'substitute', N'這項食材與你選的素食設定衝突。', N'改選符合你設定的植物性餐點。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-vegan-mollusk', N'restriction', N'全素（純植物性）', N'mollusk', 1, N'substitute', N'這項食材與你選的素食設定衝突。', N'改選符合你設定的植物性餐點。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-vegan-milk', N'restriction', N'全素（純植物性）', N'milk', 1, N'substitute', N'這項食材與你選的素食設定衝突。', N'改選符合你設定的植物性餐點。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-vegan-egg', N'restriction', N'全素（純植物性）', N'egg', 1, N'substitute', N'這項食材與你選的素食設定衝突。', N'改選符合你設定的植物性餐點。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-vegan-organs', N'restriction', N'全素（純植物性）', N'organs', 1, N'substitute', N'這項食材與你選的素食設定衝突。', N'改選符合你設定的植物性餐點。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-lactoovo-beef', N'restriction', N'蛋奶素', N'beef', 1, N'substitute', N'這項食材與你選的素食設定衝突。', N'改選符合你設定的植物性餐點。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-lactoovo-pork', N'restriction', N'蛋奶素', N'pork', 1, N'substitute', N'這項食材與你選的素食設定衝突。', N'改選符合你設定的植物性餐點。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-lactoovo-poultry', N'restriction', N'蛋奶素', N'poultry', 1, N'substitute', N'這項食材與你選的素食設定衝突。', N'改選符合你設定的植物性餐點。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-lactoovo-othermeat', N'restriction', N'蛋奶素', N'othermeat', 1, N'substitute', N'這項食材與你選的素食設定衝突。', N'改選符合你設定的植物性餐點。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-lactoovo-fish', N'restriction', N'蛋奶素', N'fish', 1, N'substitute', N'這項食材與你選的素食設定衝突。', N'改選符合你設定的植物性餐點。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-lactoovo-shell', N'restriction', N'蛋奶素', N'shell', 1, N'substitute', N'這項食材與你選的素食設定衝突。', N'改選符合你設定的植物性餐點。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-lactoovo-mollusk', N'restriction', N'蛋奶素', N'mollusk', 1, N'substitute', N'這項食材與你選的素食設定衝突。', N'改選符合你設定的植物性餐點。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-lactoovo-organs', N'restriction', N'蛋奶素', N'organs', 1, N'substitute', N'這項食材與你選的素食設定衝突。', N'改選符合你設定的植物性餐點。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-beef-beef', N'restriction', N'不吃牛肉', N'beef', 1, N'substitute', N'這項食材與你登記的不吃牛肉設定衝突。', N'可改點不含牛肉與牛骨湯的餐點。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-pork-pork', N'restriction', N'不吃豬肉', N'pork', 1, N'substitute', N'這項食材與你登記的不吃豬肉設定衝突。', N'可改點不含豬肉或豬油的餐點。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-organs-organs', N'restriction', N'不吃內臟', N'organs', 1, N'substitute', N'這項食材與你登記的不吃內臟設定衝突。', N'把內臟換成符合你限制的熟食。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-raw-raw', N'restriction', N'不吃生食', N'raw', 1, N'substitute', N'這項食材與你登記的不吃生食設定衝突。', N'可以換成完全煮熟的食材。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-lactose-lactose', N'restriction', N'乳糖不耐', N'lactose', 2, N'substitute', N'含乳糖的乳品可能引起脹氣、腹痛或腹瀉。', N'可改選無乳糖乳品，並核對登記的過敏原。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-sodium-salty', N'restriction', N'低鈉飲食', N'salty', 2, N'limit', N'這類配料或湯底常含較多鈉。', N'少用湯汁與醬料，或改點較少加工的餐點。', N'美國心臟協會｜高血壓與減鈉', N'https://www.heart.org/en/health-topics/high-blood-pressure/changes-you-can-make-to-manage-high-blood-pressure/shaking-the-salt-habit-to-lower-high-blood-pressure'),
    (N'diet-purine-organs', N'restriction', N'低普林飲食', N'organs', 2, N'limit', N'內臟含較多普林，可能增加尿酸負擔。', N'把內臟換成符合你飲食限制的配菜。', N'美國風濕病學會｜痛風管理指引', N'https://pubmed.ncbi.nlm.nih.gov/32391934/'),
    (N'diet-purine-alcohol', N'restriction', N'低普林飲食', N'alcohol', 2, N'limit', N'飲酒可能增加痛風發作風險。', N'可換成無酒精、無加糖的飲品。', N'美國風濕病學會｜痛風管理指引', N'https://pubmed.ncbi.nlm.nih.gov/32391934/'),
    (N'diet-potassium-potassium', N'restriction', N'低鉀飲食', N'potassium', 2, N'limit', N'這類食材含較多鉀，份量需要配合個人低鉀目標。', N'依你現有的低鉀計畫調整這份食材。', N'NIDDK｜慢性腎臟病飲食', N'https://www.niddk.nih.gov/health-information/kidney-disease/chronic-kidney-disease-ckd/healthy-eating-adults-chronic-kidney-disease'),
    (N'diet-potassium-ksalt', N'restriction', N'低鉀飲食', N'ksalt', 2, N'avoid', N'含鉀代鹽可能讓鉀攝取增加。', N'可用蔥薑或香草調味。', N'NIDDK｜慢性腎臟病飲食', N'https://www.niddk.nih.gov/health-information/kidney-disease/chronic-kidney-disease-ckd/healthy-eating-adults-chronic-kidney-disease'),
    (N'diet-phosphorus-phosphorus', N'restriction', N'低磷飲食', N'phosphorus', 2, N'limit', N'含磷添加物可能提高磷攝取。', N'改選少加工的食材，避開標示含磷酸鹽的配料。', N'NIDDK｜慢性腎臟病飲食', N'https://www.niddk.nih.gov/health-information/kidney-disease/chronic-kidney-disease-ckd/healthy-eating-adults-chronic-kidney-disease'),
    (N'diet-iodine-iodine', N'restriction', N'低碘飲食', N'iodine', 2, N'limit', N'海藻等含碘食材可能超過原來的低碘設定。', N'用其他符合低碘設定的配菜代替。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-fat-fatty', N'restriction', N'低脂飲食', N'fatty', 2, N'limit', N'這些油炸或高脂配料會占掉較多脂肪份量。', N'可把炸物換成蒸煮的做法，醬汁另外放。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'diet-carbs-sweet', N'restriction', N'限醣飲食', N'sweet', 2, N'substitute', N'含糖飲料會增加這餐的碳水攝取。', N'可把含糖飲料換成白開水或無糖飲料。', N'美國 CDC｜飲食與血糖', N'https://www.cdc.gov/diabetes/treatment/index.html'),
    (N'diet-texture-hard', N'restriction', N'軟質／流質飲食', N'hard', 2, N'substitute', N'硬脆食材與你登記的食物質地設定不符。', N'換成照護團隊指定的食物質地。', N'個人檔案｜已登記的飲食設定', N'/profile#food-safety'),
    (N'condition-hypertension-salty', N'condition', N'高血壓', N'salty', 2, N'limit', N'這些食品常含較多鈉，鈉攝取過多可能使血壓更難控制。', N'少喝湯汁、少加醬，醃漬肉品可換成新鮮食材。', N'美國心臟協會｜高血壓與減鈉', N'https://www.heart.org/en/health-topics/high-blood-pressure/changes-you-can-make-to-manage-high-blood-pressure/shaking-the-salt-habit-to-lower-high-blood-pressure'),
    (N'condition-heart-failure-salty', N'condition', N'心臟衰竭', N'salty', 2, N'limit', N'鈉攝取過多可能增加體液滯留，讓水腫或呼吸困難更明顯。', N'少用湯汁與醬料，份量以你設定的鈉目標為準。', N'美國心臟協會｜心臟衰竭生活調整', N'https://www.heart.org/en/health-topics/heart-failure/treatment-options-for-heart-failure/lifestyle-changes-for-heart-failure/'),
    (N'condition-hyperglycemia-sweet', N'condition', N'高血糖', N'sweet', 2, N'limit', N'含糖飲料容易讓血糖較快升高。', N'把這餐的甜飲換成白開水或無糖飲品。', N'美國 CDC｜飲食與血糖', N'https://www.cdc.gov/diabetes/treatment/index.html'),
    (N'condition-diabetes-sweet', N'condition', N'糖尿病', N'sweet', 2, N'limit', N'含糖飲料容易讓血糖較快升高。', N'把這餐的甜飲換成白開水或無糖飲品。', N'美國 CDC｜飲食與血糖', N'https://www.cdc.gov/diabetes/treatment/index.html'),
    (N'condition-ckd-ksalt', N'condition', N'慢性腎臟病', N'ksalt', 2, N'limit', N'含鉀代鹽可能提高鉀攝取，腎功能較差時較難把多餘的鉀排出。', N'先把含鉀代鹽換成香草調味，依照原有飲食計畫。', N'NIDDK｜慢性腎臟病飲食', N'https://www.niddk.nih.gov/health-information/kidney-disease/chronic-kidney-disease-ckd/healthy-eating-adults-chronic-kidney-disease'),
    (N'condition-ckd-salty', N'condition', N'慢性腎臟病', N'salty', 2, N'limit', N'這類配料通常有較多鈉，可能增加血壓及體液控制負擔。', N'可先減少醬汁與湯底。', N'NIDDK｜慢性腎臟病飲食', N'https://www.niddk.nih.gov/health-information/kidney-disease/chronic-kidney-disease-ckd/healthy-eating-adults-chronic-kidney-disease'),
    (N'condition-dialysis-ksalt', N'condition', N'末期腎病（透析）', N'ksalt', 2, N'limit', N'含鉀代鹽可能提高鉀攝取，腎功能較差時較難把多餘的鉀排出。', N'先把含鉀代鹽換成香草調味，依照原有飲食計畫。', N'NIDDK｜慢性腎臟病飲食', N'https://www.niddk.nih.gov/health-information/kidney-disease/chronic-kidney-disease-ckd/healthy-eating-adults-chronic-kidney-disease'),
    (N'condition-dialysis-salty', N'condition', N'末期腎病（透析）', N'salty', 2, N'limit', N'這類配料通常有較多鈉，可能增加血壓及體液控制負擔。', N'可先減少醬汁與湯底。', N'NIDDK｜慢性腎臟病飲食', N'https://www.niddk.nih.gov/health-information/kidney-disease/chronic-kidney-disease-ckd/healthy-eating-adults-chronic-kidney-disease'),
    (N'condition-gout-alcohol', N'condition', N'痛風／高尿酸血症', N'alcohol', 2, N'limit', N'酒精可能增加痛風發作風險。', N'可改選不含酒精的飲品。', N'美國風濕病學會｜痛風管理指引', N'https://pubmed.ncbi.nlm.nih.gov/32391934/'),
    (N'condition-gout-organs', N'condition', N'痛風／高尿酸血症', N'organs', 2, N'limit', N'動物內臟含較多普林，可能增加尿酸負擔。', N'把這餐的內臟換成符合你限制的配菜。', N'美國風濕病學會｜痛風管理指引', N'https://pubmed.ncbi.nlm.nih.gov/32391934/'),
    (N'condition-reflux-coffee', N'condition', N'胃食道逆流', N'coffee', 1, N'limit', N'咖啡或濃茶可能讓部分人的逆流症狀加重。', N'平常喝了會不舒服時，可改喝白開水。', N'NIDDK｜胃食道逆流與飲食', N'https://www.niddk.nih.gov/health-information/digestive-diseases/acid-reflux-ger-gerd-adults/eating-diet-nutrition'),
    (N'condition-reflux-fatty', N'condition', N'胃食道逆流', N'fatty', 1, N'limit', N'油炸、高脂食物可能讓部分人的逆流症狀更明顯。', N'平常吃了會不舒服時，改點蒸煮料理。', N'NIDDK｜胃食道逆流與飲食', N'https://www.niddk.nih.gov/health-information/digestive-diseases/acid-reflux-ger-gerd-adults/eating-diet-nutrition');

-- Each entry cites the corresponding product label or patient leaflet.
INSERT @rule VALUES
    (N'med-lercanidipine-grapefruit', N'medication', N'Lercanidipine', N'grapefruit', 3, N'avoid', N'葡萄柚會減慢 Lercanidipine 的代謝，使藥物濃度升高，可能讓血壓降得過低。', N'服用期間請避開葡萄柚及葡萄柚汁。', N'愛爾蘭 HPRA｜Lercanidipin STADA 病人用藥說明', N'https://assets.hpra.ie/products/Human/15096/5ce8bd34-6642-4010-9f36-b07151ec5430.pdf#page=2'),
    (N'med-lercanidipine-alcohol', N'medication', N'Lercanidipine', N'alcohol', 2, N'avoid', N'酒精可能加強 Lercanidipine 的降血壓效果和副作用。', N'服用期間可選白開水或標示無酒精的飲品。', N'愛爾蘭 HPRA｜Lercanidipin STADA 病人用藥說明', N'https://assets.hpra.ie/products/Human/15096/5ce8bd34-6642-4010-9f36-b07151ec5430.pdf#page=2'),
    (N'med-verapamil-grapefruit', N'medication', N'Verapamil', N'grapefruit', 2, N'avoid', N'葡萄柚汁可能升高 Verapamil 的血中濃度，增加頭暈或低血壓等副作用風險。', N'Isoptin 仿單建議服用期間避開葡萄柚和葡萄柚汁。', N'紐西蘭 Medsafe｜Isoptin／Isoptin SR（Verapamil）仿單', N'https://www.medsafe.govt.nz/Profs/Datasheet/i/IsoptintabSRtab.pdf#page=8'),
    (N'med-lovastatin-grapefruitjuice', N'medication', N'Lovastatin', N'grapefruitjuice', 2, N'avoid', N'葡萄柚汁可能增加 Lovastatin 濃度，提高肌肉損傷風險。', N'服用期間可用白開水替代葡萄柚汁。', N'美國 FDA｜Altoprev（Lovastatin）仿單', N'https://www.accessdata.fda.gov/drugsatfda_docs/label/2024/021316s037lbl.pdf#page=4'),
    (N'med-colchicine-grapefruit', N'medication', N'Colchicine', N'grapefruit', 3, N'avoid', N'葡萄柚可能使 Colchicine 濃度升高，增加副作用或中毒的風險。', N'服用期間請避開葡萄柚及葡萄柚汁。', N'DailyMed｜Colcrys（Colchicine）仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=d6adc880-5499-4691-93f3-27c87902d5fc'),
    (N'med-metformin-alcohol', N'medication', N'Metformin', N'alcohol', 2, N'limit', N'一次大量或長期過量飲酒會提高 Metformin 相關乳酸中毒的風險。', N'用藥期間避免喝酒過量。這餐可改選無酒精飲品。', N'DailyMed｜Metformin hydrochloride 仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=239834b0-121a-4903-b3ee-90bb4db4753b'),
    (N'med-gliclazide-alcohol', N'medication', N'Gliclazide', N'alcohol', 2, N'avoid', N'飲酒可能讓 Gliclazide 用藥期間的血糖更難控制。喝酒又沒吃飯時更容易發生低血糖。', N'Diamicron MR 的用藥說明建議避免酒精，這餐可換成無酒精飲品。', N'愛爾蘭 HPRA｜Diamicron MR（Gliclazide）病人用藥說明', N'https://www.hpra.ie/img/uploaded/swedocuments/675708ea-53af-4d43-9043-db58198d29e2.pdf#page=3'),
    (N'med-glimepiride-alcohol', N'medication', N'Glimepiride', N'alcohol', 2, N'limit', N'酒精可能讓 Glimepiride 的降血糖效果增強或減弱，血糖較難控制，也可能發生低血糖。', N'這餐可把酒換成白開水或無酒精飲品。', N'DailyMed｜Glimepiride 仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=8ff0de99-272e-4e68-9caf-69f3f146ac29'),
    (N'med-cetirizine-alcohol', N'medication', N'Cetirizine', N'alcohol', 2, N'avoid', N'酒精可能加重 Cetirizine 引起的嗜睡。', N'服用期間請避開酒精，可換成無酒精飲品。', N'DailyMed｜Zyrtec Allergy（Cetirizine）藥品標示', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=2c1ecee3-c2c1-25a2-e063-6294a90aad54'),
    (N'med-sertraline-alcohol', N'medication', N'Sertraline', N'alcohol', 2, N'avoid', N'Sertraline 可能讓人想睡或反應變慢。用藥說明建議服藥期間避免飲酒。', N'可把酒換成無酒精飲品。', N'DailyMed｜Sertraline 病人用藥說明', N'https://dailymed.nlm.nih.gov/dailymed/medguide.cfm?setid=410d1ab4-cd1e-2b24-e054-00144ff88e88'),
    (N'med-fluoxetine-alcohol', N'medication', N'Fluoxetine', N'alcohol', 2, N'avoid', N'Fluoxetine 可能影響警覺或反應。用藥說明建議服藥期間避免飲酒。', N'可把酒換成無酒精飲品。', N'DailyMed｜Prozac（Fluoxetine）病人用藥說明', N'https://dailymed.nlm.nih.gov/dailymed/medguide.cfm?setid=c88f33ed-6dfb-4c5e-bc01-d8e36dd97299'),
    (N'med-escitalopram-alcohol', N'medication', N'Escitalopram', N'alcohol', 2, N'avoid', N'Escitalopram 可能讓人想睡或反應變慢。用藥說明建議服藥期間避免飲酒。', N'可把酒換成無酒精飲品。', N'DailyMed｜Lexapro（Escitalopram）病人用藥說明', N'https://dailymed.nlm.nih.gov/dailymed/medguide.cfm?setid=e2fc3b79-3424-43e3-99c7-7ac5017b0b70'),
    (N'med-ibuprofen-alcohol', N'medication', N'Ibuprofen', N'alcohol', 1, N'limit', N'仿單提醒，用 Ibuprofen 時若每天喝三杯或更多酒精飲品，會增加胃出血風險。', N'用藥期間避免大量或經常飲酒，這餐可改用白開水。', N'DailyMed｜Ibuprofen 非處方藥標示', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=e16c4fef-4fb7-4652-83f8-d84e66272123'),
    (N'med-acetaminophen-alcohol', N'medication', N'Acetaminophen', N'alcohol', 1, N'limit', N'仿單提醒，用 Acetaminophen 時若每天喝三杯或更多酒精飲品，可能增加嚴重肝損傷風險。', N'用藥期間避免大量或經常飲酒，這餐可改用白開水。', N'DailyMed｜Tylenol Regular Strength（Acetaminophen）藥品標示', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=1622f694-4d63-4c56-8737-fae31f0ecfb7'),
    (N'med-hydrochlorothiazide-alcohol', N'medication', N'Hydrochlorothiazide', N'alcohol', 2, N'limit', N'酒精可能加重 Hydrochlorothiazide 相關的姿勢性低血壓，起身時可能更容易頭暈。', N'這餐可改選無酒精飲品。', N'DailyMed｜Hydrochlorothiazide 仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=03b7e52e-0003-47c3-af12-93ef00800b37'),
    (N'med-propranolol-alcohol', N'medication', N'Propranolol', N'alcohol', 2, N'limit', N'酒精可能使 Propranolol 的血中濃度升高，增加頭暈或血壓過低的風險。', N'這餐可改選無酒精飲品。', N'DailyMed｜Propranolol hydrochloride 錠劑仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=e289160e-0f3a-4667-b8ba-9c93fbf21a30'),
    (N'med-alendronate-drinks', N'medication', N'Alendronate', N'alendronate-drinks', 2, N'timing', N'用咖啡、果汁或其他飲品搭配 Alendronate 口服錠，會降低藥物吸收。', N'早上起床先用白開水服藥，依 Fosamax 仿單至少等 30 分鐘再吃早餐或喝其他飲品。', N'DailyMed｜Fosamax（Alendronate）仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=14e931fd-2c5f-4d90-b7db-5980706f4a56'),
    (N'med-levothyroxine-walnut-soy', N'medication', N'Levothyroxine', N'levothyroxine-walnut-soy', 2, N'timing', N'核桃或大豆粉與 Levothyroxine 同食可能降低藥物吸收。', N'將服藥與這類食材分開，間隔以你藥袋上的空腹服用指示為準。', N'DailyMed｜Synthroid（Levothyroxine）仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=0cede55d-8b05-433b-bf10-67d5fe4a4399');

INSERT @rule
SELECT CONCAT('med-',LOWER(Drug),'-ksalt'), 'medication', Drug, 'ksalt', Severity, 'avoid',
       CONCAT(N'含鉀代鹽與 ',Drug,N' 搭配可能使血鉀升高，嚴重時會影響心律。'),
       N'低鈉鹽若含氯化鉀，開藥醫師未同意前請先避開。可用香草或蔥調味。', Title, Url
FROM (VALUES
    (N'Lisinopril', 2, N'DailyMed｜Zestril（Lisinopril）仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=838c2d78-d2d8-4981-9ec9-e50ef9e1a5d8'),
    (N'Enalapril', 2, N'DailyMed｜Vasotec（Enalapril）仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=39631f1f-5d19-43c1-b504-bf56d991ed97'),
    (N'Captopril', 2, N'DailyMed｜Captopril 仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=3b789f16-b291-4012-be39-af3beec3ff9a'),
    (N'Ramipril', 2, N'DailyMed｜Altace（Ramipril）仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=0fc34cd8-86e6-4034-73bd-4263a68ba046'),
    (N'Losartan', 2, N'DailyMed｜Cozaar（Losartan）仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=9949448f-c3b9-44ee-94ed-c1aca8c90f39'),
    (N'Valsartan', 2, N'美國 FDA｜Diovan（Valsartan）仿單', N'https://www.accessdata.fda.gov/drugsatfda_docs/label/2026/021283Orig1s062lbl.pdf#page=7'),
    (N'Telmisartan', 2, N'美國 FDA｜Micardis（Telmisartan）仿單', N'https://www.accessdata.fda.gov/drugsatfda_docs/label/2022/020850s045lbl.pdf#page=9'),
    (N'Irbesartan', 2, N'DailyMed｜Avapro（Irbesartan）仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=7885b2a8-be4e-48ab-8113-4e6ab791eb98'),
    (N'Candesartan', 2, N'DailyMed｜Atacand（Candesartan）仿單', N'https://www.dailymed.nlm.nih.gov/dailymed/fda/fdaDrugXsl.cfm?setid=94a59260-d2b6-464a-b5b9-bbc599e57e10&type=display'),
    (N'Olmesartan', 2, N'DailyMed｜Benicar（Olmesartan）仿單', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=dc3f1fd4-5578-4c5d-be7b-12e3f8f3e7df'),
    (N'Eplerenone', 3, N'DailyMed｜Inspra（Eplerenone）仿單', N'https://dailymed.nlm.nih.gov/dailymed/fda/fdaDrugXsl.cfm?setid=1a52bedc-8e2c-4116-a296-a87770676b4a&type=display')
) AS SaltLabels(Drug,Severity,Title,Url);

-- The profile stores the ingredient, so formulation-specific administration instructions belong in the label audit.
INSERT @rule VALUES
    (N'med-furosemide-alcohol', N'medication', N'Furosemide', N'alcohol-drinks', 2, N'limit', N'酒精可能加重這個利尿劑造成的姿勢性低血壓，站起來時更容易頭暈。', N'這餐可改喝無酒精飲品。', N'DailyMed｜Lasix（Furosemide）仿單，注意事項', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=2c9b4d8f-0770-482d-a9e6-9c616a440b1a'),
    (N'med-indapamide-alcohol', N'medication', N'Indapamide', N'alcohol-drinks', 2, N'limit', N'Natrilix 仿單指出，喝酒可能加重這個利尿劑造成的姿勢性低血壓，站起來時更容易頭暈。', N'這餐可改喝無酒精飲品。', N'澳洲｜Natrilix（Indapamide）核准仿單，4.4 節', N'https://apps.medicines.org.au/files/sepnatri.pdf#page=3'),
    (N'med-amlodipine-grapefruit', N'medication', N'Amlodipine', N'grapefruit', 2, N'limit', N'臺灣脈優仿單指出，部分人與葡萄柚併用可能加強降血壓效果，造成頭暈或血壓過低。', N'脈優仿單建議避免同食，這餐可換成其他水果或飲品。', N'臺灣｜脈優（Amlodipine）仿單，交互作用', N'https://www.csh.org.tw/into/pharm/DESC/NORV.pdf'),
    (N'med-diltiazem-grapefruitjuice', N'medication', N'Diltiazem', N'grapefruitjuice', 1, N'limit', N'Cardizem CD 仿單指出，葡萄柚汁可能提高 Diltiazem 的血中濃度，使藥效或副作用增強。', N'這餐可換掉葡萄柚汁。若已喝且出現頭暈，請告知開藥醫師或藥師。', N'紐西蘭 Medsafe｜Cardizem CD（Diltiazem）仿單，4.5 節', N'https://www.medsafe.govt.nz/profs/Datasheet/c/CardizemCDcap.pdf#page=12'),
    (N'med-pitavastatin-alcohol', N'medication', N'Pitavastatin', N'alcohol-drinks', 1, N'limit', N'服用這個降血脂藥時，大量飲酒可能提高肝損傷的風險。', N'避免大量飲酒，這餐可改喝無酒精飲品。', N'DailyMed｜Livalo（Pitavastatin）仿單，5.3 節', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=44dcbf97-99ec-427c-ba50-207e0069d6d2'),
    (N'med-pravastatin-alcohol', N'medication', N'Pravastatin', N'alcohol-drinks', 1, N'limit', N'服用這個降血脂藥時，大量飲酒可能提高肝損傷的風險。', N'避免大量飲酒，這餐可改喝無酒精飲品。', N'美國 FDA｜Pravachol（Pravastatin）仿單，5.3 節', N'https://www.accessdata.fda.gov/drugsatfda_docs/label/2022/019898s070lbl.pdf#page=5'),
    (N'med-rosuvastatin-alcohol', N'medication', N'Rosuvastatin', N'alcohol-drinks', 1, N'limit', N'服用這個降血脂藥時，大量飲酒可能提高肝損傷的風險。', N'避免大量飲酒，這餐可改喝無酒精飲品。', N'DailyMed｜Crestor（Rosuvastatin）仿單，5.3 節', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=325a5d0e-9a72-4015-9fcd-1655fb504cee'),
    (N'med-dapagliflozin-alcohol', N'medication', N'Dapagliflozin', N'alcohol-drinks', 1, N'limit', N'過量飲酒是使用這個降血糖藥時誘發酮酸中毒的風險因素之一。', N'避免過量飲酒，這餐可改喝無酒精飲品。', N'DailyMed｜Farxiga（Dapagliflozin）仿單，5.1 節', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=ef9e9c8c-5460-4193-952a-0c249dd071bd'),
    (N'med-empagliflozin-alcohol', N'medication', N'Empagliflozin', N'alcohol-drinks', 1, N'limit', N'過量飲酒是使用這個降血糖藥時誘發酮酸中毒的風險因素之一。', N'避免過量飲酒，這餐可改喝無酒精飲品。', N'DailyMed｜Jardiance（Empagliflozin）仿單，5.1 節', N'https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=942a82a4-cbbd-4e44-9965-8d03f767912b');

IF EXISTS (SELECT 1 FROM @rule s LEFT JOIN dbo.MEDICATION_CATALOG m ON m.INGREDIENT=s.Subject
    WHERE s.Kind='medication' AND m.MEDICATION_ID IS NULL)
    THROW 51017, 'Food safety seed references an unknown medication.', 1;

DECLARE @changedRule TABLE (RuleId varchar(85) PRIMARY KEY, OldKind varchar(14), OldMedicationId int, OldSubject nvarchar(150));
UPDATE t SET KIND=s.Kind,MEDICATION_ID=m.MEDICATION_ID,
    SUBJECT_NAME=CASE WHEN s.Kind<>'medication' THEN s.Subject END,FOOD_KEY=s.FoodKey,SEVERITY=s.Severity,
    ACTION=s.ActionName,IMPACT=s.Impact,ADVICE=s.Advice,SOURCE_TITLE=s.SourceTitle,SOURCE_URL=s.SourceUrl,VERIFIED_ON='20261205'
OUTPUT inserted.RULE_ID,deleted.KIND,deleted.MEDICATION_ID,deleted.SUBJECT_NAME INTO @changedRule
FROM dbo.FOOD_SAFETY_RULES t JOIN @rule s ON s.RuleId=t.RULE_ID
LEFT JOIN dbo.MEDICATION_CATALOG m ON s.Kind='medication' AND m.INGREDIENT=s.Subject
WHERE EXISTS (
    SELECT t.KIND,t.MEDICATION_ID,t.SUBJECT_NAME,t.FOOD_KEY,t.SEVERITY,t.ACTION,t.IMPACT,t.ADVICE,t.SOURCE_TITLE,t.SOURCE_URL
    EXCEPT
    SELECT s.Kind,m.MEDICATION_ID,CASE WHEN s.Kind<>'medication' THEN s.Subject END,s.FoodKey,s.Severity,s.ActionName,
           s.Impact,s.Advice,s.SourceTitle,s.SourceUrl
);

INSERT dbo.FOOD_SAFETY_RULES
    (RULE_ID,KIND,MEDICATION_ID,SUBJECT_NAME,FOOD_KEY,SEVERITY,ACTION,IMPACT,ADVICE,SOURCE_TITLE,SOURCE_URL,VERIFIED_ON)
OUTPUT inserted.RULE_ID,NULL,NULL,NULL INTO @changedRule
SELECT s.RuleId,s.Kind,m.MEDICATION_ID,CASE WHEN s.Kind<>'medication' THEN s.Subject END,s.FoodKey,
    s.Severity,s.ActionName,s.Impact,s.Advice,s.SourceTitle,s.SourceUrl,'20261205'
FROM @rule s
LEFT JOIN dbo.MEDICATION_CATALOG m ON s.Kind='medication' AND m.INGREDIENT=s.Subject
WHERE NOT EXISTS (SELECT 1 FROM dbo.FOOD_SAFETY_RULES t WHERE t.RULE_ID=s.RuleId);

-- Meal reports and recipes hold snapshots. Invalidate only the users affected by the changed rules.
DECLARE @affectedUser TABLE (UserId int PRIMARY KEY);
WITH ChangedSubjects AS (
    SELECT r.KIND,r.MEDICATION_ID,r.SUBJECT_NAME FROM dbo.FOOD_SAFETY_RULES r
    WHERE EXISTS (SELECT 1 FROM @changedRule c WHERE c.RuleId=r.RULE_ID)
       OR EXISTS (SELECT 1 FROM @changedFood f WHERE f.FoodKey=r.FOOD_KEY)
    UNION
    SELECT OldKind,OldMedicationId,OldSubject FROM @changedRule WHERE OldKind IS NOT NULL
)
INSERT @affectedUser
SELECT u.USER_ID FROM dbo.USER_MEDICATIONS u JOIN ChangedSubjects s ON s.KIND='medication' AND s.MEDICATION_ID=u.MEDICATION_ID
UNION
SELECT u.USER_ID FROM dbo.USER_DISEASES u JOIN dbo.DISEASE_CATEGORIES c ON c.CAT_ID=u.CATEGORY_ID
JOIN ChangedSubjects s ON s.KIND='condition' AND s.SUBJECT_NAME=c.CAT_NAME
UNION
SELECT u.USER_ID FROM dbo.USER_DIET_RESTRICTIONS u JOIN dbo.DIET_RESTRICTION_CATEGORIES c ON c.RESTRICTION_ID=u.RESTRICTION_ID
JOIN ChangedSubjects s ON s.SUBJECT_NAME=c.RESTRICTION_NAME
 AND s.KIND=CASE c.RESTRICTION_TYPE WHEN N'過敏原' THEN 'allergy' WHEN N'飲食禁忌' THEN 'restriction' END;

UPDATE u SET AI_CONTEXT_VERSION=AI_CONTEXT_VERSION+1 FROM dbo.USERS u JOIN @affectedUser a ON a.UserId=u.USER_ID;
UPDATE j SET STATUS=N'failed',ERROR_CODE=N'stale_context',ERROR_MESSAGE=N'AI context changed',RESULT_JSON=NULL,
    LEASED_BY=NULL,LEASE_EXPIRES_AT=NULL,COMPLETED_AT=COALESCE(COMPLETED_AT,SYSUTCDATETIME()),UPDATED_AT=SYSUTCDATETIME()
FROM dbo.AI_JOBS j JOIN @affectedUser a ON a.UserId=j.OWNER_USER_ID
WHERE j.JOB_TYPE=N'healthy_recipe_recommendation' AND j.STATUS IN (N'queued',N'running',N'succeeded');

COMMIT;
