'use strict';
// Order follows the exported Taiwanese Food classifier. Its last output
// ("other") has no menu entry. A high score is insufficient on its own:
// the independent scene description must support the visible food family.
// Values are titles only. Never infer an ingredient list from a recipe.
const beef=/牛肉|牛排|牛腱|牛筋|牛腩|牛肋|肥牛|牛片|牛五花|牛柳/;
const pork=/豬|豚|五花肉|控肉|爌肉|蹄膀|蹄髈/;
const chicken=/(?<!火)雞(?!蛋|精|粉|湯塊|尾酒|豆)|雞湯/;
const duck=/鴨(?!蛋|血)/, rib=/(?<!牛|羊)排骨|小排|豬肋/;
const rice=/米飯|白飯|肉飯|米粒|炒飯|飯糰|飯$|飯[、，]|飯配|丼/;
const noodle=/麵(?!包|皮|衣|粉|團|糰|餅|腸|筋|糊|疙瘩|線)|麪|烏龍麵/;
const sweetPotato=/地瓜(?!葉)|甘薯|番薯|蕃薯/;
const shell=/蛤|蜆|文蛤|海瓜子/;
const soup=/湯|羹|清燉|燉盅|燉品/;
const ice=/冰|冰沙|刨冰|雪花/;
const shrimp=/蝦(?!味|醬|皮|米|餅)/;
const egg=/(?<![皮鴨魚])蛋(?!白質|糕|奶素|黃醬)/;
const pepper=/辣椒|紅椒|乾辣椒|宮保/;
const mince=/肉末|絞肉|肉燥|碎肉|滷肉|魯肉|肉臊|肉醬|肉丁/;
const {riceNoodle}=require('./foodnet-staples.cjs');
const menu=[
 ['肉圓',/肉圓|肉圜|肉丸.*(?:粉皮|透明)|(?:粉皮|透明).*肉丸/],
 ['牛肉麵',beef,noodle],
 ['牛肉湯',beef,soup],
 ['鹹蛋苦瓜',/鹹蛋|鹹鴨蛋|鹽蛋/,/苦瓜/],
 ['白菜滷',/白菜/,/滷|燉|煮|燴|煨|羹/],
 ['滷肉飯',mince,rice],
 ['黑糖糕',/黑糖|紅糖/,/糕|蒸餅/],
 ['珍珠奶茶',/珍珠|粉圓|波霸/,/奶茶|鮮奶茶/],
 ['草仔粿',/青團|草粿|草仔|艾草|鼠麴|綠色(?:麻糬|米糕|粿)/],
 ['香菇雞湯',/香菇|冬菇/,chicken,soup],
 ['涼拌小黃瓜',/小黃瓜|小胡瓜|青瓜|黃瓜/],
 ['棺材板',/吐司|厚片|麵包盒/,/濃湯|白醬|奶油醬|奶汁/],
 ['涼麵',noodle,/涼|冷|拌麵|麻醬|芝麻醬/],
 ['紅蟳米糕',/紅蟳|螃蟹|蟹肉|大閘蟹|螃蠏/,/米糕|糯米|油飯/],
 ['炸雞排',chicken,/炸|酥|裹粉|麵衣/,/排|雞胸|肉片/],
 ['排骨酥湯',rib,soup,/酥|炸/],
 ['魷魚絲',/魷魚|透抽/,/絲|條/],
 ['蛋餅',egg,/餅|麵皮|餅皮|粉漿/],
 ['八寶冰',ice,/八寶|紅豆|綠豆|粉圓|花豆|芋圓/],
 ['砂鍋魚頭',/魚頭/,/鍋|湯/],
 ['土魠魚羹',/土魠|土托|馬鮫/,soup],
 ['鱔魚意麵',/鱔/,noodle],
 ['炒泡麵',/泡麵|速食麵|即食麵|方便麵/,/炒|拌|乾麵/],
 ['炒米粉',riceNoodle,/炒|拌|乾/],
 ['薑母鴨',duck,/薑/,/鍋|湯|燉|煮/],
 ['烤玉米',/玉米(?!筍|粒|片)/,/烤|串|棒|整根/],
 ['烤香腸',/香腸|臘腸/,/串|烤|烘/],
 ['客家小炒',/魷魚|透抽/,/肉/,/芹菜|豆干|豆乾/],
 ['酸辣湯',/湯|羹/,/酸辣|豆腐|蛋花|木耳/],
 ['台式三明治',/三明治|三文治|夾心吐司/],
 ['大腸蚵仔麵線',/大腸|豬腸/,/蚵仔|牡蠣|生蠔/,/麵線/],
 ['鐵蛋',/滷蛋|鐵蛋|鵪鶉蛋|鳥蛋/],
 ['雞腳凍',/雞腳|鳳爪|雞爪/],
 ['肉乾',/肉乾|肉片乾|肉脯|肉干|肉紙/],
 ['宮保雞丁',chicken,pepper,/雞丁|雞肉丁|雞塊|雞肉/],
 ['滷味',/滷味|滷水|滷製|滷菜|滷拼/],
 ['芒果冰',/芒果/,ice],
 ['紅油抄手',/抄手|餛飩|雲吞/,/紅油|辣油|辣椒|辣醬/],
 ['虱目魚肚粥',/虱目魚|虱目/,/粥|稀飯/,/魚肚/],
 ['麻糬',/糯米糰|糯米團|麻糬|麻糍|麻薯|糯米糍|糯米球/],
 ['綠豆沙牛奶',/綠豆/,/牛奶|鮮奶|乳汁/],
 ['羊肉炒麵',/羊肉/,noodle,/炒/],
 ['羊肉爐',/羊肉|羊排/,/爐|燉|煮|羊肉湯|鍋/],
 ['鍋燒意麵',/鍋燒|意麵|炸麵/,/湯|鍋/],
 ['夜市牛排',/牛排/,/鐵板|黑胡椒|麵|荷包蛋|煎蛋/],
 ['牛軋糖',/牛軋|牛紮|牛轧|軟糖|奶糖/],
 ['蚵嗲',/蚵仔|牡蠣|鮮蚵|生蠔/,/炸|酥/],
 ['蚵仔煎',/蚵仔|牡蠣|鮮蚵|生蠔/,/煎|蛋|粉漿/],
 ['木瓜牛奶',/木瓜/,/牛奶|鮮奶/],
 ['花生糖',/花生/,/糖|甜點|酥餅/],
 ['胡椒餅',/餅|燒包|肉包/,/胡椒|肉餡|包肉/],
 ['豬血湯',/豬血(?!糕)/,soup],
 ['鳳梨酥',/鳳梨|菠蘿餡/,/酥|糕|餅/],
 ['大腸臭臭鍋',/大腸|豬腸/,/臭豆腐|臭臭鍋/,/鍋/],
 ['鍋貼',/鍋貼|煎餃|煎水餃|煎包餃/],
 ['皮蛋豆腐',/皮蛋|松花蛋/,/豆腐/],
 ['粽子',/粽|糯米|米粿/],
 ['小卷米粉',/小卷|中卷|小管|透抽/,riceNoodle],
 ['爌肉飯',pork,/爌肉|控肉|滷肉|五花肉|東坡肉|扣肉|紅燒肉|豬腹/,rice],
 ['烤地瓜',sweetPotato,/烤|烘|帶皮/],
 ['旗魚黑輪',/旗魚/,/黑輪|魚漿|甜不辣/],
 ['鹽酥雞',chicken,/炸雞|酥雞|雞米花|炸雞塊|雞肉塊|炸物/],
 ['金牛角麵包',/牛角|可頌/,/麵包|牛角|可頌/],
 ['蔥爆牛肉',beef,/蔥/],
 ['蔥油餅',/蔥/,/餅|煎麵皮/],
 ['蝦仁炒蛋',shrimp,egg],
 ['番茄炒蛋',/番茄|蕃茄/,egg],
 ['海鮮粥',/海鮮|蝦|蟹|干貝|蚵仔|魚片|蛤蜊|小卷/,/粥|稀飯/],
 ['麻油雞湯',chicken,/麻油|香油|芝麻油/,soup],
 ['蝦仁飯',shrimp,rice],
 ['四神湯',/四神|薏仁|薏米|蓮子/,soup],
 ['刈包',/刈包|割包|掛包|虎咬豬|饅頭|夾肉包|蒸包|肉包/],
 ['麻辣鴨血',/鴨血/,/辣|麻辣/],
 ['水煎包',/煎包|包子|生煎|小籠包|肉包|菜包/],
 ['豆酥鱈魚',/鱈魚/,/豆酥/],
 ['芋頭糕',/芋頭|芋粿/,/糕|粿/],
 ['滷豬腳',/豬腳|豬蹄|蹄膀|豬腿庫/,/滷|燉|燒|燜|煮/],
 ['臭豆腐',/臭豆腐|豆腐塊|炸豆腐|煎豆腐/],
 ['生炒花枝羹',/花枝|墨魚/,/羹|濃湯/],
 ['生炒鴨肉羹',duck,/羹|濃湯/],
 ['絲瓜蛤蜊',/絲瓜/,shell],
 ['薑絲大腸',/薑/,/大腸|豬腸/],
 ['炒蛤蜊',shell,/炒|九層塔|塔香/],
 ['拔絲地瓜',sweetPotato,/糖|蜜|甜|拔絲/],
 ['太陽餅',/太陽餅|奶油酥餅|麥芽餅|酥餅/],
 ['糖醋排骨',rib,/糖醋|酸甜|咕咾/],
 ['地瓜球',sweetPotato,/球|丸|圓/],
 ['潤餅',/潤餅|春捲|薄餅捲|餅皮捲|蔬菜捲/],
 ['貢丸湯',/貢丸|肉丸|丸子|肉圓/,soup],
 ['大腸包小腸',/香腸|小腸/,/米腸|糯米腸|大腸/],
 ['糖葫蘆',/糖葫蘆|糖衣|串|糖漿/,/水果|草莓|番茄|山楂|糖葫蘆/],
 ['湯圓',/湯圓|元宵|糯米球|糯米丸|糯米團|圓子/],
 ['芋圓',/芋圓|芋頭丸|芋頭球/],
 ['三杯雞',chicken,/三杯|九層塔|塔香|麻油/],
 ['筒仔米糕',/米糕|糯米飯|油飯/],
 ['火雞肉飯',/火雞/,rice],
 ['蘿蔔糕',/蘿蔔|菜頭/,/粿|糕/],
 ['麻花捲',/麻花|扭結|辮子/],
 ['車輪餅',/車輪餅|紅豆餅|大判燒|銅鑼燒|奶油餅|夾心餅/],
 ['小籠包',/小籠|湯包|蒸餃|水晶餃|包子|蒸包|肉包|湯餃/],
 ['蛋黃酥',/蛋黃/,/餅|酥|糕/]
];
if(menu.length!==101) throw Error('Taiwan dish vocabulary mismatch');
// Do not discard a named staple, specific meal constraint or a safety cue
// if the original title was its only mention. Composite dishes keep their title.
const protect=[beef,pork,duck,chicken,rib,noodle,rice,riceNoodle,egg,shrimp,shell,
 /羊肉|羊排/,/鹹蛋|皮蛋|燻蛋/,/餃/,/湯|羹|鍋/,/粥|稀飯/,/蛋餅/,/沙拉/,/炒飯/,/粽/,/酒/,
 /魚/,/魷|小卷|花枝|墨魚/,/蛤蜊/,/牡蠣|蚵/,/蟹/,/蝦/,/章魚/,/花生/,/芝麻/,/堅果|腰果|核桃|杏仁/,
 /豆腐/,/黃豆|大豆|豆漿/,/奶|乳/,/葡萄柚|西柚|文旦/,/納豆/,/起司|乳酪/,/咖啡/,/麥/,/燕麥/,/薑/,/栗子/,/辣/];
const specific=[beef,pork,duck,chicken,rib,egg,shrimp,shell,
 /羊肉/,/火雞/,/魚/,/蟹/,/魷|小卷|花枝|墨魚/,/牡蠣|蚵/,/花生/,/麻油/,/豆腐/,/豆酥/,/芝麻|胡麻/,
 /奶|乳/,/肉乾|肉干/,/蛋黃/,/蛋白/,/鴨血/,/豬血/,/皮蛋/,/大腸/,/香菇/,/薑/,/蚵/,/香腸/];
function refine(dish, scores) {
 const first=scores?.[0];
 if(!dish || !Number.isInteger(first?.id)||first.id<0||first.id>=menu.length||
    !Number.isFinite(first.p)||first.p<.95||first.p>1||!Number.isFinite(first.similarity)||!(first.similarity>=.35&&first.similarity<=1.00001)) return dish;
 const title=dish.category;
 if(!title || !dish.ingredients?.length || dish.stapleUnclear ||
    /（|未明|不明|無法|不確定|配|餐盒|便當|拼盤|與|搭|附|組合|套餐|、|\+|雙主|雙拼/.test(title))return dish;
 const text=[title,...dish.ingredients].join('、');
 if(/尚待|種類未明|待確認|帶骨禽肉|禽肉絲|加料|無糖|無奶|無麩|不含|素食|素肉|植物肉|素雞|素鴨|素牛|仿肉|純素|蛋奶素|全素|酒精|葡萄柚|藥|保健/.test(text))return dish;
 const [name,...features]=menu[first.id];
 if(title.includes(name)||features.some(v=>!v.test(text)))return dish;
 if(protect.some(v=>v.test(title)&&!v.test(name)&&!dish.ingredients.some(x=>v.test(x))))return dish;
 if(specific.some(v=>v.test(name)&&!v.test(text)))return dish;
 const keep=title.match(/麵線|水餃|湯餃|泡麵|炒麵|拉麵|餛飩|烏龍|義大利|河粉|鴨腿|豬排|牛排|米飯|炒飯|炸飯|滷肉飯/);
 if((riceNoodle.test(title)&&!riceNoodle.test(name))||(keep&&!name.includes(keep[0])))return dish;
 if(/^(?:紅豆|花生|芝麻|薑汁|桂圓|綠豆|紫米|花生仁|酒釀|薑母|薑|桂花|甜)湯$/.test(title)&&/^(?:湯圓|芋圓)$/.test(name))
   return {...dish,category:title+'配'+name};
 // A style suggestion must not replace an already more specific description.
 if(/冰|湯|羹|湯品|鍋物|火鍋|麵包|甜湯|刨冰|炒飯|甜品|燉飯/.test(title)
     && !/冰|湯|羹|鍋|麵包|糕|酥|餅|甜點/.test(name)) return dish;
 if((/沙拉|沙拉醬|生菜捲|漢堡|蛋糕|派|奶昔|果汁|包裝|調理包|拉麵|豬排|鴨肉飯|咖哩|丼|丼飯|壽司|飯糰|披薩|比薩|炸雞腿|魚排|燴飯|便當|湯麵|意大利/.test(title)&&!name.includes(title))||
    (/牛軋糖/.test(name)&&!/牛軋|牛紮/.test(text))||
    (name==='牛肉湯'&&noodle.test(text))||
    (name==='涼拌小黃瓜'&&/炒|烤|熟|燉|沙拉|湯|飯/.test(text))||
    (name==='臭豆腐'&&/麻婆|家常|紅燒|鮮奶|皮蛋/.test(text))) return dish;
 return {...dish,category:name};
}
// A bolder style inference needs both a strong visual class and a visible
// family. No recipe is expanded into a list of guessed ingredients. Never
// erase a prior allergy/protein cue, resolve species, or rename a combo here.
const styles=new Map([
 ['三杯雞', [chicken,/燒|炒|煲|燜|油亮|砂鍋|陶鍋|鍋燒/]],
 ['白菜滷', [/白菜|大白菜/,/菜/]],
 ['四神湯', [/薏仁|薏米|蓮子|豬腸|豬肚|小腸|大腸|腸子/,soup]],
 ['爌肉飯', [/豬腹|五花|焢肉|扣肉|肥肉|紅燒肉|帶皮肉|東坡肉/,rice]],
 ['滷肉飯', [/肉燥|絞肉|肥肉|紅燒肉|滷肉|魯肉|碎肉|五花肉/,rice]],
 ['筒仔米糕', [/油飯|八寶飯|糯米|米糕|肉燥飯|滷肉飯|筒狀|圓筒/,rice]],
 ['紅蟳米糕', [/蟹|紅蟳/,rice]],
 ['炒米粉', [riceNoodle,/乾|拌|炒|麵食/]],
 ['鍋燒意麵', [noodle,/湯|鍋|海鮮|意麵/]],
 ['炒泡麵', [/炒麵|炒泡麵|炒拉麵|乾拌|炒即食麵/,noodle]],
 ['貢丸湯', [/丸子|肉丸|肉球|圓形肉/,soup]],
 ['排骨酥湯',[rib,soup]],
 ['薑絲大腸', [/大腸|豬腸/,/炒|薑/]],
 ['臭豆腐', [/豆腐/,/泡菜|炸|滷/]],
 ['鹹蛋苦瓜', [/苦瓜/,/金沙|蛋/]],
 ['客家小炒', [/魷魚|透抽|肉絲|肉片/,/豆乾|芹菜|魷魚|透抽/,/炒/]],
 ['棺材板', [/吐司|厚片|方形麵包|麵包盒/,/白醬|焗|湯|濃稠|醬汁/]],
 ['大腸包小腸', [/香腸/,/米腸|糯米|米飯|飯|捲/]],
 ['刈包', [/饅頭|蒸包|刈包|割包|肉燥包|夾肉包|肉包/,/肉/]],
 ['胡椒餅', [/餅|包子|燒包/,/芝麻|肉|餡/]],
 ['烤香腸', [/香腸/]],
 ['肉乾', [/乾肉|肉片|肉乾|肉脯/,/風乾|肉乾|乾燥|曬乾|乾肉/]],
 ['潤餅', [/春捲|捲餅|薄餅捲|蔬菜捲|餅皮捲|餅皮/]],
 ['水煎包', [/煎/,/包子|煎餃|餡餅|菜包|生煎|煎包/]],
 ['紅油抄手', [/抄手|餛飩|雲吞/]],
 ['黑糖糕', [/糕|蒸餅|蛋糕塊/]],
 ['太陽餅', [/酥皮|月餅|老婆餅|酥餅|麥芽餅/]],
 ['草仔粿', [/粿|糯米|糕/,/草|綠|青/]],
 ['糖葫蘆', [/糖|蜜|糖漬|糖衣|糖串|串/,/草莓|山楂|番茄|蘋果|葡萄|水果|紅柿/]],
 ['麻糬', [/糯米|麻糬|糰子|糯米糍|椰絲球/]]
]);
const complex=/（|未明|不明|無法|不確定|配|餐盒|便當|拼盤|與|搭|附|組合|套餐|、|\+|雙主|雙拼/;
function strongStyle(dish,c){
 if(!c||!Number.isInteger(c.id)||c.id<0||c.id>=menu.length||
    !Number.isFinite(c.p)||c.p<.985||c.p>1||!Number.isFinite(c.similarity)||c.similarity<.48||c.similarity>1.0001||
    !dish?.category||!dish.ingredients?.length||dish.stapleUnclear||complex.test(dish.category))return dish;
 const name=menu[c.id][0],markers=styles.get(name),text=[dish.category,...dish.ingredients].join('、');
 // A named single product or a more specific pastry/dumpling/sauce
 // would otherwise contradict the new title while remaining in the list.
 if(dish.ingredients.some(k=>k===dish.category || /餃子|水餃|煎餃|^.+(?:蛋糕|糕點|糕|粿)$/.test(k) ||
   (/醬$/.test(k)&&/紅油|麻醬|胡椒|三杯|糖醋/.test(name))))return dish;
 if(!markers||dish.category.includes(name)||markers.some(re=>!re.test(text)))return dish;
 if(/尚待|種類未明|待確認|帶骨禽肉|禽肉絲|加料|無糖|無奶|無麩|不含|素食|素肉|植物肉|素雞|素鴨|素牛|仿肉|純素|蛋奶素|全素|酒精|葡萄柚|藥品|保健|藥物|沙拉|咖哩|義大利|沙威瑪|墨西哥|漢堡|披薩|壽司|炸雞|牛排|排餐|豬排|雞排|魚排|拉麵|麻婆|壽喜燒|麻辣|螺螄粉|海苔飯捲/.test(text))return dish;
 if(protect.some(v=>v.test(dish.category)&&!v.test(name)&&!dish.ingredients.some(x=>v.test(x))))return dish;
 if(specific.some(v=>v.test(name)&&!v.test(text)))return dish;
 // Do not drop a base or replace one type of starch or cooking method with another.
 if((noodle.test(text)||riceNoodle.test(text))&&!/麵|米粉/.test(name))return dish;
 if(/湯|羹|鍋|粥/.test(text)&&!/湯|羹|鍋|粥|棺材板/.test(name))return dish;
 if(/炒飯|蓋飯|咖哩飯|便當/.test(text)&&!name.includes('飯'))return dish;
 if(/義式|日式|越南|韓式|泰式|法式|印度/.test(text))return dish;
 return {...dish,category:name};
}
function combine(dish,scores){
 const prior=refine(dish,scores);
 return prior===dish?strongStyle(dish,scores?.[0]):prior;
}
module.exports={refine:combine};
