const paleIngredientReview = {
  raw: true, bestEffort: true, maxTokens: 171,
  prompt: '找碗裡淺色小塊的輪廓：沿著尖端到另一端看，若一邊尖一邊鼓、微彎像瓣狀，帶縱向筋紋或多顆大小不一，是蒜瓣。完整剝殼的蛋近乎對稱光滑橢圓，橫切可見蛋白環和蛋黃；豆腐有平面和切角。湯色和菜名不做依據。先用一短句寫實際見到的特徵和位置，再另起一行只選「蒜頭」「蛋」「都有」「豆腐」「其他」「不確定」。',
};
const cookedEggReview = {
  raw: true, bestEffort: true, maxTokens: 171,
  prompt: '先看碗盤裡不同位置，是否有白色蛋白與中央蛋黃相連、蛋黃切面被蛋白環包住、好幾顆大小接近而均勻光滑的完整橢圓，或煮熟蛋在湯裡呈不規則細薄飄帶、炒蛋有折疊團塊、蛋餅切面有獨立的蛋層。白色帶稜角的豆腐、蒜瓣、反光油花、起司與餅皮都不算。用一句實際看見的樣子與位置描述，一律另起一行選「蛋白蛋黃」「全蛋」「蛋花」「炒蛋」「蛋層」「未見」「不確定」。',
};
const braisedEggReview = {
  raw: true, bestEffort: true, maxTokens: 171,
  prompt: '沿著盤邊和食物交疊處，看醬色相近的食物中是否有滷蛋的一部分。辨認有連續弧面而沒有豆腐切角的完整或部分遮住的橢圓物，或蛋切開顯出蛋白包著蛋黃的截面。單一部位若只有反光、圓角豆腐、菇蓋、醬汁或看不清，當成未見或不確定。豆腐和滷蛋可以同時出現，不能用菜名推測。請先用一句話描寫實際看見的形狀與盤內位置，另起一行只選「滷蛋」「未見」「不確定」。',
};

const eggForm = /雞蛋|鴨蛋|鴿蛋|鵪鶉蛋|鳥蛋|煎蛋|蒸蛋|炒蛋|滷蛋|水煮蛋|茶葉蛋|溏心蛋|糖心蛋|半熟蛋|溫泉蛋|水波蛋|太陽蛋|鹹蛋|鐵蛋|蛋餅(?!皮)|蛋捲|蛋花|玉子燒|荷包蛋|蛋黃|皮蛋/;
const wholeEgg = /雞蛋|鴨蛋|鴿蛋|鵪鶉蛋|鳥蛋|滷蛋|水煮蛋|茶葉蛋|溏心蛋|糖心蛋|半熟蛋|溫泉蛋|皮蛋|鹹蛋|鐵蛋/;
const preparedEgg = /煎蛋|蒸蛋|炒蛋|水波蛋|太陽蛋|蛋餅(?!皮)|蛋捲|蛋花|玉子燒|荷包蛋|蛋黃/;
const garlic = /蒜頭|大蒜|蒜瓣/;
const beanCurd = /豆腐|豆乾|豆干|豆皮/;
const hasEgg = label => label === '蛋' || eggForm.test(label);
const repeatScope = /湯|羹|鍋|肉骨茶/;
const braised = /滷味|(?:滷|紅燒).*豆腐|滷豆乾/;
const coloredYolk = /(?:金黃|橘|橙|淡黃|黃色|黃澄澄).{0,8}蛋黃|蛋黃.{0,8}(?:金黃|橘|橙|淡黃|黃色)/;
const ambiguousEgg = label => (wholeEgg.test(label) || label === '蛋') && !/溏心蛋|糖心蛋|半熟蛋/.test(label);

function readAnswer(text) {
  const rows = text?.split(/\r?\n/).map(line => line.trim()).filter(Boolean) ?? [];
  const last = rows.pop()?.replace(/[「」*。]/g, '');
  // Some responses give the visible egg ribbons and their location in one sentence, omitting the final label.
  if (!rows.length && last && /蛋花/.test(last) && /湯[中面底]|碗[中內]|散[佈布]/.test(last) &&
      /細薄|飄帶|絮狀|絲狀/.test(last) && !/(?:沒有|未見|無|不像|並非|不是).{0,6}蛋花/.test(last))
    return { choice:'蛋花', detail:last };
  return { choice:last, detail: rows.join(' ') };
}

function paleAlternative({ choice, detail }) {
  const trace = detail.replace(/(?:無|沒有|未見|缺少|不具|並非|不像)(?:明顯)?(?:縱向[筋紋理路]+|蒜瓣|瓣狀|切角|稜角|平面)/g, '');
  if (choice === '蒜頭' && /瓣狀|蒜瓣|縱向[筋紋理路]+|一端尖|一邊尖/.test(trace)) return '蒜頭';
  if (choice === '豆腐' && /平面|切面|切角|平[坦整直]|方形|稜角|邊角/.test(trace)) return '豆腐';
  return null;
}

async function reviewPaleIngredient(reviewPhoto) {
  return paleAlternative(readAnswer(await reviewPhoto(paleIngredientReview)));
}

function visibleEgg({ choice, detail }) {
  switch (choice) {
    case '蛋白蛋黃': return /蛋黃/.test(detail) && /蛋白|中央|切面|環/.test(detail) ? '蛋' : null;
    case '蛋花': return /飄帶|波紋|細絲|片狀|絮狀|細薄|絲狀|薄片/.test(detail) ? '蛋花' : null;
    case '炒蛋': return /折|捲|團塊|凝固/.test(detail) ? '炒蛋' : null;
    case '蛋層': return /蛋層|蛋皮/.test(detail) && /疊|薄|切面|餅皮|餡/.test(detail) ? '蛋' : null;
    case '全蛋': return /光滑|光亮|平滑/.test(detail) && /橢圓|圓潤|均勻|對稱/.test(detail) ? '蛋' : null;
    default: return null;
  }
}

async function reviewEggIngredients(prediction, reviewPhoto) {
  const { category, ingredients } = prediction;
  const labels = [category, ...ingredients];
  const soup = repeatScope.test(category) || ingredients.some(food => /高湯|湯底|湯汁/.test(food));
  const ambiguousWhole = soup && labels.some(ambiguousEgg);
  const cookedInSauce = braised.test(category);
  const lookForMissedEgg = !labels.some(hasEgg) &&
    ((soup && ingredients.some(label => beanCurd.test(label))) || cookedInSauce || /炒麵/.test(category));
  if (!ambiguousWhole && !lookForMissedEgg) return prediction;

  if (ambiguousWhole) {
    const replacement = await reviewPaleIngredient(reviewPhoto);
    if (!replacement) return prediction;
    const prepared = labels.some(label => preparedEgg.test(label));
    const distinctEgg = readAnswer(await reviewPhoto(cookedEggReview));
    // Whole ovals alone are the source of this ambiguity; a separated yolk, curd or ribbon is independent evidence.
    const hasYolk = distinctEgg.choice === '蛋白蛋黃' && coloredYolk.test(distinctEgg.detail);
    const texturedEgg = ['炒蛋', '蛋花', '蛋層'].includes(distinctEgg.choice) && visibleEgg(distinctEgg);
    if (prepared || hasYolk || texturedEgg || /都有|蛋與蒜|蛋和蒜/.test(distinctEgg.detail)) return prediction;

    const withoutEgg = ingredients.filter(label => !ambiguousEgg(label));
    const term = replacement === '蒜頭' ? garlic : beanCurd;
    const correctedName = ambiguousEgg(category) ? category.replace(wholeEgg, replacement) : category;
    if (!withoutEgg.some(label => term.test(label))) withoutEgg.splice(Math.min(withoutEgg.length, 15), 0, replacement);
    return { ...prediction, category: correctedName, ingredients: withoutEgg };
  }

  if (cookedInSauce) {
    const candidate = readAnswer(await reviewPhoto(braisedEggReview));
    const oval = /弧面|圓潤|橢圓/.test(candidate.detail) && /光滑|光亮|無切角|沒有切角|未見切角/.test(candidate.detail);
    if (candidate.choice === '滷蛋' && (oval || coloredYolk.test(candidate.detail)))
      return { ...prediction, ingredients: [...ingredients.slice(0, 15), '滷蛋'] };
    return prediction;
  }
  const evidence = readAnswer(await reviewPhoto(cookedEggReview));
  const name = visibleEgg(evidence);
  if (!name) return prediction;
  if (evidence.choice === '全蛋') {
    const pale = readAnswer(await reviewPhoto(paleIngredientReview));
    if (pale.choice !== '蛋' && pale.choice !== '都有') return prediction;
  }
  return { ...prediction, ingredients: [...ingredients.slice(0, 15), name] };
}

module.exports = { reviewEggIngredients, reviewPaleIngredient };
